using BizConnect.CommunityEvent.Domain;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using BizConnect.CommunityEvent.Application.Events;
using BizConnect.CommunityEvent.Application.Voting;
using BizConnect.CommunityEvent.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using BizConnect.Tenancy;

namespace BizConnect.CommunityEvent.API.Integration;

public sealed class CommunityLifecycleDispatcher(CommunityEventDbContext db, CommunityParticipantNames names,
    IHttpClientFactory clients, IConfiguration config, TimeProvider clock, NotificationBrokerPublisher? broker = null)
{
    public async Task<bool> DispatchOneAsync(CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var message = await db.OutboxMessages.FromSqlInterpolated($"""
            SELECT * FROM outbox_messages WHERE event_type = 'CommunityLifecycleNotice'
            AND (payload::jsonb ->> 'NotBefore')::timestamptz <= {now}
            AND (status = {OutboxStatus.PENDING.ToString()} OR (status = {OutboxStatus.FAILED.ToString()} AND next_attempt_at <= {now}))
            ORDER BY occurred_at,event_id LIMIT 1 FOR UPDATE SKIP LOCKED
            """).SingleOrDefaultAsync(ct);
        if (message is null) return false;
        try
        {
            var notice = JsonSerializer.Deserialize<CommunityLifecycleNotice>(message.Payload)
                ?? throw new InvalidOperationException();
            var recipients = notice.AccountIds;
            BizConnect.CommunityEvent.Domain.Integration.OutboxMessage? continuation = null;
            if (notice.ObjectType == "VOTING_SESSION")
            {
                var session = await db.VotingSessions.AsNoTracking().SingleAsync(s => s.VotingSessionId == notice.ObjectId && s.TenantId == notice.TenantId, ct);
                if (notice.TopicCode == "VOTING_OPENED" && (session.Status != VotingSessionStatus.OPEN || now >= session.ClosesAt))
                { message.MarkPublished(now); await db.SaveChangesAsync(ct); await tx.CommitAsync(ct); return true; }
                var members = await db.VoteEligibilities.Where(e => e.VotingSessionId == notice.ObjectId)
                    .OrderBy(e => e.MembershipId).Skip((notice.Page - 1) * 100).Take(101).Select(e => e.MembershipId).ToArrayAsync(ct);
                recipients = (await names.ReadAsync(notice.TenantId, members.Take(100).ToArray(), [], ct))
                    .Where(n => n.AccountId is not null).Select(n => n.AccountId!.Value).Distinct().ToArray();
                if (members.Length > 100)
                {
                    var next = notice with { Page = notice.Page + 1 };
                    var id = new Guid(SHA256.HashData(Encoding.UTF8.GetBytes($"community-lifecycle:{notice.OriginalEventId:D}:{next.Page}")).AsSpan(0, 16));
                    continuation = CommunityLifecycleMessages.Create(id, next, now);
                }
            }
            if (recipients.Length > 0) await NotifyAsync(message.EventId, notice, recipients, ct);
            if (continuation is not null) db.OutboxMessages.Add(continuation);
            message.MarkPublished(now);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch { message.ScheduleRetry("COMMUNITY_LIFECYCLE_DELIVERY_UNAVAILABLE", now); }
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return true;
    }

    private async Task NotifyAsync(Guid id, CommunityLifecycleNotice notice, Guid[] recipients, CancellationToken ct)
    {
        var title = notice.TopicCode switch
        {
            "VOTING_OPENED" => "Mời tham gia biểu quyết",
            "VOTING_RESULTS_PUBLISHED" => "Đã công bố kết quả biểu quyết",
            _ => "Đăng ký sự kiện đã được cập nhật"
        };
        if (broker is not null && await broker.TryPublishAsync(id,notice.TenantId,"IN_APP",new {
            eventId=id,notice.TopicCode,notice.TenantId,title,body=notice.Title,notice.ObjectType,notice.ObjectId,recipientAccountIds=recipients },ct)) return;
        if (!Uri.TryCreate(config["NotificationInApp:BaseUrl"], UriKind.Absolute, out var endpoint) || endpoint.Scheme != "https" ||
            endpoint.AbsolutePath != "/" || endpoint.UserInfo.Length > 0 || endpoint.Query.Length > 0 || endpoint.Fragment.Length > 0 ||
            !string.Equals(endpoint.Authority, config["NotificationInApp:AllowedAuthority"], StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException();
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(endpoint, "api/internal/notifications/in-app"));
        request.Headers.Add("X-Community-Delivery-KeyId", config["NotificationInApp:KeyId"]);
        request.Headers.Add("X-Community-Delivery-Credential", config["NotificationInApp:Credential"]);
        request.Content = JsonContent.Create(new { eventId = id, notice.TopicCode, notice.TenantId, title,
            body = notice.Title, notice.ObjectType, notice.ObjectId, recipientAccountIds = recipients });
        using var response = await clients.CreateClient(nameof(CommunityLifecycleDispatcher)).SendAsync(request, ct);
        response.EnsureSuccessStatusCode();
    }
}

public sealed class CommunityLifecycleWorker(IServiceScopeFactory scopes, IConfiguration config, TimeProvider clock,
    TenantWorkScopes tenants, ILogger<CommunityLifecycleWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try
            {
                await tenants.ForEachAsync(async _ =>
                {
                    await using var scope = scopes.CreateAsyncScope();
                    var db = scope.ServiceProvider.GetRequiredService<CommunityEventDbContext>();
                    var now = clock.GetUtcNow();
                    var voting = await db.VotingSessions.AsNoTracking().Where(s => s.Status == VotingSessionStatus.OPEN && s.ClosesAt <= now)
                        .OrderBy(s => s.ClosesAt).Take(100).Select(s => new { s.TenantId, s.VotingSessionId }).ToArrayAsync(ct);
                    foreach (var s in voting)
                        await scope.ServiceProvider.GetRequiredService<IVotingRepository>().WithLockedAsync(s.TenantId, s.VotingSessionId, session =>
                        { if (session.Status == VotingSessionStatus.OPEN && session.ClosesAt <= now) session.Close(now); return Task.FromResult(true); }, ct);
                    var events = await db.Events.AsNoTracking().Where(e => e.Status == EventStatus.OPEN && (e.StartsAt <= now || e.RegistrationClosesAt <= now ||
                        (e.Capacity == null || db.EventRegistrations.Count(r => r.EventId == e.EventId && (r.Status == EventRegistrationStatus.CONFIRMED || r.Status == EventRegistrationStatus.PENDING_PAYMENT)) < e.Capacity) &&
                        db.EventRegistrations.Any(r => r.EventId == e.EventId && r.Status == EventRegistrationStatus.WAITLISTED)) ||
                        e.Status != EventStatus.CANCELLED && e.Status != EventStatus.COMPLETED && db.EventRegistrations.Any(r => r.EventId == e.EventId &&
                            r.Status == EventRegistrationStatus.PENDING_PAYMENT && (r.HoldExpiresAt ?? r.RegisteredAt.AddMinutes(15)) <= now))
                        .OrderBy(e => e.UpdatedAt).Take(100).Select(e => new { e.TenantId, e.EventId }).ToArrayAsync(ct);
                    foreach (var item in events)
                    {
                        try
                        {
                            await using var eventScope = scopes.CreateAsyncScope();
                            var services = eventScope.ServiceProvider;
                            var repository = services.GetRequiredService<IEventRepository>();
                            var billing = services.GetRequiredService<BillingEventFeeClient>();
                            await repository.WithLockedAsync(item.TenantId, item.EventId, async e =>
                            {
                                if (e.Status == EventStatus.OPEN && (now >= e.StartsAt || e.RegistrationClosesAt <= now))
                                { e.Transition("close", now); repository.MarkEventChanged(e); }
                                foreach (var r in (await repository.LifecycleRegistrationsAsync(e.EventId, ct)).Where(r =>
                                    r.Status == EventRegistrationStatus.PENDING_PAYMENT && (r.HoldExpiresAt ?? r.RegisteredAt.AddMinutes(15)) <= now))
                                {
                                    try
                                    {
                                        if (r.BillingInvoiceId is not null)
                                        {
                                            var invoice = await billing.InvoiceAsync(e.TenantId, r.RegistrationId, ct);
                                            if (invoice?.Status == "PAID")
                                            { r.ConfirmVerifiedPayment(e, invoice.InvoiceId, await repository.OccupiedAsync(e.EventId, ct)); continue; }
                                        }
                                        await billing.CancelUnpaidAsync(e.TenantId, r.RegistrationId, [r.RegistrationId], ct);
                                        r.CancelFailedPayment(now);
                                    }
                                    catch (EventPaymentConflictException) { /* Money collected or provider still processing: keep the reserved seat. */ }
                                }
                                return true;
                            }, ct);
                        }
                        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
                        catch { logger.LogWarning("An event lifecycle update failed; its payment holds remain reserved and other events continue."); }
                    }
                    if (!string.IsNullOrWhiteSpace(config["NotificationInApp:BaseUrl"]) || config.GetValue("NotificationBroker:Enabled",false))
                        for (var i = 0; i < 20; i++)
                        {
                            await using var delivery = scopes.CreateAsyncScope();
                            if (!await delivery.ServiceProvider.GetRequiredService<CommunityLifecycleDispatcher>().DispatchOneAsync(ct)) break;
                        }
                }, () => logger.LogWarning("Community lifecycle cycle failed for one association; payment holds and notifications will retry safely."), ct);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { return; }
            catch { logger.LogWarning("Community lifecycle cycle failed; payment holds and notifications will retry safely."); }
            try { await Task.Delay(TimeSpan.FromSeconds(15), ct); }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { return; }
        }
    }
}
