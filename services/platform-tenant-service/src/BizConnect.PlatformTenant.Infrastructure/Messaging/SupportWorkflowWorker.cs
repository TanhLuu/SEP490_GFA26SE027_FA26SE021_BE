using System.Net.Http.Json;
using System.Text.Json;
using BizConnect.PlatformTenant.Application.Features.TenantSupportRequests;
using BizConnect.PlatformTenant.Application.IntegrationEvents;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Infrastructure.Persistence;
using BizConnect.PlatformTenant.Infrastructure.Persistence.Stores;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace BizConnect.PlatformTenant.Infrastructure.Messaging;
public sealed class SupportNoticeDispatcher(PlatformTenantDbContext db, PlatformMachineClient machine, IHttpClientFactory clients, IConfiguration config, IHostEnvironment environment, TimeProvider clock) : ISupportNoticeTransport
{
    public async Task<bool> SendOneAsync(CancellationToken ct)
    {
        if (!Uri.TryCreate(config["NotificationSupport:BaseUrl"], UriKind.Absolute, out var address))
            return false;
        if (address.Scheme != "https" && !(environment.IsDevelopment() && address.Scheme == "http" && address.IsLoopback))
            throw new InvalidOperationException("Support notification destination must use HTTPS.");
        if (!string.IsNullOrEmpty(address.UserInfo) || address.Query.Length > 0 || address.Fragment.Length > 0)
            throw new InvalidOperationException("Invalid support notification destination.");
        if (!string.Equals(address.Authority, config["NotificationSupport:AllowedAuthority"], StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Support notification authority is not allowed.");
        var now = clock.GetUtcNow();
        OutboxMessage? notice;
        await using (var tx = await db.Database.BeginTransactionAsync(ct))
        {
            notice = await db.OutboxMessages.FromSqlInterpolated($"""
                SELECT * FROM outbox_messages WHERE event_type IN ({SupportRules.NoticeEvent}, {"platform.tenant.status_changed.v1"}, {SubscriptionRenewalNotice.EventType}, {BizConnect.PlatformTenant.Application.Features.AssociationVerification.AssociationVerificationRules.NoticeEvent})
                AND (status='PENDING' OR (status='FAILED' AND next_attempt_at <= {now}))
                AND (lease_until IS NULL OR lease_until <= {now}) ORDER BY occurred_at,event_id
                LIMIT 1 FOR UPDATE SKIP LOCKED
                """).SingleOrDefaultAsync(ct);
            if (notice is null)
                return false;
            notice.Claim(Guid.NewGuid(), now, TimeSpan.FromSeconds(180));
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }

        var token = notice.ClaimToken;
        string? error = null;
        try
        {
            object payload;
            if (notice.EventType == SubscriptionRenewalNotice.EventType)
            {
                var fact = JsonSerializer.Deserialize<RenewalFact>(notice.Payload) ?? throw new InvalidOperationException();
                var current = await db.TenantSubscriptions.AsNoTracking().SingleAsync(s => s.SubscriptionId == fact.SubscriptionId && s.TenantId == fact.TenantId, ct);
                var terms = await db.TenantSubscriptions.AsNoTracking().Where(s => s.TenantId == fact.TenantId).ToArrayAsync(ct);
                var active = await db.Tenants.AsNoTracking().AnyAsync(t => t.TenantId == fact.TenantId && t.Status == TenantStatus.ACTIVE, ct);
                // Payment can complete between scheduling and delivery; obsolete reminders are acknowledged silently.
                if (!active || SubscriptionRenewalNotice.Days(current, terms, clock.GetUtcNow()) != fact.Days)
                    payload = null!;
                else
                {
                    var recipients = await machine.SendAsync("Iam", HttpMethod.Get, $"api/internal/platform-tenant/support-recipients?tenantId={fact.TenantId:D}&side=AA", fact.TenantId, "iam.tenant-access.manage", null, ct);
                    var ids = recipients.GetProperty("accountIds").EnumerateArray().Select(x => x.GetGuid()).Distinct().ToArray();
                    if (ids.Length is < 1 or > 1000)
                        throw new InvalidOperationException();
                    payload = new
                    {
                        EventId = notice.EventId,
                        TopicCode = SubscriptionRenewalNotice.Topic,
                        TenantId = fact.TenantId,
                        Title = fact.Days == 1 ? "Gói nền tảng sẽ hết hạn trong 24 giờ" : "Gói nền tảng sắp hết hạn",
                        Body = $"Kỳ gói kết thúc vào {fact.EndsAt:dd/MM/yyyy HH:mm} UTC. Hãy gia hạn để tiếp tục sử dụng.",
                        ObjectType = "PLATFORM_SUBSCRIPTION",
                        ObjectId = fact.SubscriptionId,
                        RecipientAccountIds = ids
                    };
                }
            }
            else if (notice.EventType == BizConnect.PlatformTenant.Application.Features.AssociationVerification.AssociationVerificationRules.NoticeEvent)
            {
                var fact = JsonSerializer.Deserialize<LegalFact>(notice.Payload, new JsonSerializerOptions(JsonSerializerDefaults.Web)) ?? throw new InvalidOperationException();
                if (fact.TenantId == Guid.Empty || fact.VerificationId == Guid.Empty || fact.Side is not ("AA" or "SA"))
                    throw new InvalidOperationException();
                var tenant = await db.Tenants.AsNoTracking().SingleAsync(t => t.TenantId == fact.TenantId, ct);
                var operating = tenant.Status is TenantStatus.ACTIVE or TenantStatus.SUSPENDED;
                Guid[] ids;
                if (fact.Side == "AA" && !operating)
                {
                    // An association being set up has no association grants yet: tell its assigned administrator.
                    ids = await db.AssociationRegistrations.AsNoTracking().Where(r => r.ApprovedTenantId == fact.TenantId).Select(r => r.SubmittedByAccountId).Distinct().ToArrayAsync(ct);
                }
                else
                {
                    var recipients = await machine.SendAsync("Iam", HttpMethod.Get, $"api/internal/platform-tenant/support-recipients?tenantId={fact.TenantId:D}&side={fact.Side}", fact.TenantId, "iam.tenant-access.manage", null, ct);
                    ids = recipients.GetProperty("accountIds").EnumerateArray().Select(x => x.GetGuid()).Distinct().ToArray();
                }

                if (ids.Length is < 1 or > 1000)
                    throw new InvalidOperationException();
                var(title, body) = (fact.Side, fact.Status) switch
                {
                    ("SA", _) => ("Có hồ sơ pháp lý hiệp hội cần duyệt", $"{tenant.LegalName} đã gửi hồ sơ pháp lý. Mở hàng đợi hồ sơ để xem và duyệt."),
                    (_, "APPROVED") => ("Hồ sơ pháp lý đã được duyệt", "Hiệp hội đã được xác minh pháp lý. Bạn có thể tiếp tục chọn gói và thanh toán."),
                    (_, "REJECTED") => ("Hồ sơ pháp lý bị từ chối", "Mở Hồ sơ pháp lý để xem lý do và nộp lại hồ sơ."),
                    (_, "NEED_MORE_INFO") => ("Hồ sơ pháp lý cần bổ sung", "Quản trị nền tảng yêu cầu bổ sung giấy tờ. Mở Hồ sơ pháp lý để xem nội dung cần bổ sung."),
                    (_, "CANCELLED") => ("Yêu cầu xác minh lại đã hủy", "Quản trị nền tảng đã hủy yêu cầu xác minh lại hồ sơ pháp lý."),
                    _ => ("Yêu cầu xác minh lại hồ sơ pháp lý", "Quản trị nền tảng yêu cầu hiệp hội nộp lại giấy tờ. Mở Hồ sơ pháp lý để xem giấy tờ và hạn nộp.")};
                payload = new
                {
                    EventId = notice.EventId,
                    TopicCode = "TENANT_STATUS_CHANGED",
                    TenantId = fact.Side == "AA" && operating ? fact.TenantId : (Guid? )null,
                    Title = title,
                    Body = body,
                    ObjectType = "ASSOCIATION_VERIFICATION",
                    ObjectId = fact.Side == "SA" ? fact.TenantId : fact.VerificationId,
                    RecipientAccountIds = ids
                };
            }
            else if (notice.EventType == "platform.tenant.status_changed.v1")
            {
                var fact = JsonSerializer.Deserialize<TenantFact>(notice.Payload, new JsonSerializerOptions(JsonSerializerDefaults.Web)) ?? throw new InvalidOperationException();
                if (fact.TenantId == Guid.Empty || fact.Status is not ("ACTIVE" or "SUSPENDED") || string.IsNullOrWhiteSpace(fact.Reason))
                    throw new InvalidOperationException();
                var recipients = await machine.SendAsync("Iam", HttpMethod.Get, $"api/internal/platform-tenant/support-recipients?tenantId={fact.TenantId:D}&side=AA", fact.TenantId, "iam.tenant-access.manage", null, ct);
                var ids = recipients.GetProperty("accountIds").EnumerateArray().Select(x => x.GetGuid()).Distinct().ToArray();
                if (ids.Length is < 1 or > 1000)
                    throw new InvalidOperationException();
                payload = new
                {
                    EventId = notice.EventId,
                    TopicCode = "TENANT_STATUS_CHANGED",
                    TenantId = fact.TenantId,
                    Title = fact.Status == "SUSPENDED" ? "Hiệp hội đang tạm đình chỉ" : "Hiệp hội được khôi phục hoạt động",
                    Body = $"Lý do: {fact.Reason}. Mở trang hiệp hội để xem thông tin và gửi hỗ trợ.",
                    ObjectType = "TENANT",
                    ObjectId = fact.TenantId,
                    RecipientAccountIds = ids
                };
            }
            else
            {
                var fact = JsonSerializer.Deserialize<Fact>(notice.Payload) ?? throw new InvalidOperationException();
                Guid[] ids;
                if (fact.CompanyId is { } company && fact.Side is "AA" or "BUSINESS")
                    ids = [fact.RequesterAccountId ?? throw new InvalidOperationException()]; // The business owner who asked.
                else
                {
                    // The service token is bound to the subject: the association, or the requesting company for platform recipients.
                    var subject = fact.RecipientTenantId ?? fact.TenantId ?? fact.CompanyId ?? throw new InvalidOperationException();
                    var query = (fact.RecipientTenantId ?? fact.TenantId)is { } tenant ? $"tenantId={tenant:D}" : $"companyId={subject:D}";
                    var recipients = await machine.SendAsync("Iam", HttpMethod.Get, $"api/internal/platform-tenant/support-recipients?{query}&side={(fact.Side == "AA_RECEIVER" ? "AA" : fact.Side)}", subject, "iam.tenant-access.manage", null, ct);
                    ids = recipients.GetProperty("accountIds").EnumerateArray().Select(x => x.GetGuid()).Distinct().ToArray();
                }

                if (ids.Length is < 1 or > 1000)
                    throw new InvalidOperationException();
                var activity = await db.SupportMessages.AsNoTracking().SingleAsync(x => x.MessageId == fact.MessageId && x.SupportRequestId == fact.RequestId, ct);
                payload = new
                {
                    EventId = notice.EventId,
                    TopicCode = "SUPPORT_UPDATED",
                    TenantId = fact.RecipientTenantId ?? fact.TenantId,
                    Title = activity.Kind switch
                    {
                        BizConnect.PlatformTenant.Domain.Enums.SupportMessageKind.CREATED => "Có yêu cầu hỗ trợ mới",
                        BizConnect.PlatformTenant.Domain.Enums.SupportMessageKind.RESOLVE => "Yêu cầu hỗ trợ đã được giải quyết",
                        _ => "Yêu cầu hỗ trợ có cập nhật"
                    },
                    Body = "Mở yêu cầu hỗ trợ để xem nội dung và phản hồi.",
                    ObjectType = fact.Side == "AA_RECEIVER" ? "ASSOCIATION_SUPPORT_REQUEST" : "SUPPORT_REQUEST",
                    ObjectId = fact.RequestId,
                    RecipientAccountIds = ids
                };
            }

            if (payload is not null)
            {
                using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(address, "api/internal/notifications/in-app"));
                request.Headers.Add("X-Platform-Delivery-KeyId", config["NotificationSupport:KeyId"]);
                request.Headers.Add("X-Platform-Delivery-Credential", config["NotificationSupport:Credential"]);
                request.Content = JsonContent.Create(payload);
                using var response = await clients.CreateClient("SupportNotifications").SendAsync(request, ct);
                if (!response.IsSuccessStatusCode)
                    throw new HttpRequestException();
            }
        }
        catch (OperationCanceledException)when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch
        {
            error = "SUPPORT_NOTIFICATION_UNAVAILABLE";
        }

        now = clock.GetUtcNow();
        var owned = db.OutboxMessages.Where(x => x.EventId == notice.EventId && x.ClaimToken == token && x.LeaseUntil > now);
        if (error is null)
            await owned.ExecuteUpdateAsync(s => s.SetProperty(x => x.Status, OutboxMessageStatus.PUBLISHED).SetProperty(x => x.PublishedAt, now).SetProperty(x => x.ClaimToken, (Guid? )null).SetProperty(x => x.LeaseUntil, (DateTimeOffset? )null).SetProperty(x => x.NextAttemptAt, (DateTimeOffset? )null).SetProperty(x => x.LastError, (string? )null), ct);
        else
            await owned.ExecuteUpdateAsync(s => s.SetProperty(x => x.Status, OutboxMessageStatus.FAILED).SetProperty(x => x.RetryCount, x => x.RetryCount + 1).SetProperty(x => x.LastError, error).SetProperty(x => x.NextAttemptAt, (DateTimeOffset? )now.AddMinutes(Math.Min(60, 1 + notice.RetryCount * 2))).SetProperty(x => x.ClaimToken, (Guid? )null).SetProperty(x => x.LeaseUntil, (DateTimeOffset? )null), ct);
        db.ChangeTracker.Clear();
        return true;
    }

    private sealed record RenewalFact(Guid TenantId, Guid SubscriptionId, DateTimeOffset EndsAt, int Days);
    private sealed record TenantFact(Guid TenantId, string Status, string Reason);
    private sealed record LegalFact(Guid TenantId, Guid VerificationId, string Status, string Kind, string Side);
    private sealed record Fact(Guid? TenantId, Guid RequestId, Guid MessageId, string Side, Guid? CompanyId = null, Guid? RequesterAccountId = null, Guid? RecipientTenantId = null);
}

public sealed class SupportWorkflowWorker(IServiceScopeFactory scopes, IConfiguration config, TimeProvider clock, ILogger<SupportWorkflowWorker> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        if (!config.GetValue("SupportWorkflow:Enabled", true))
            return;
        var nextScan = DateTimeOffset.MinValue;
        while (!ct.IsCancellationRequested)
        {
            try
            {
                using var scope = scopes.CreateScope();
                if (clock.GetUtcNow() >= nextScan)
                {
                    await scope.ServiceProvider.GetRequiredService<MediatR.IMediator>().Send(new BizConnect.PlatformTenant.Application.Features.TenantSupportRequests.Commands.CleanupSupportAttachments.CleanupSupportAttachmentsCommand(clock.GetUtcNow()), ct);
                    nextScan = clock.GetUtcNow().AddMinutes(5);
                }

                await scope.ServiceProvider.GetRequiredService<MediatR.IMediator>().Send(new BizConnect.PlatformTenant.Application.Features.OutboxDelivery.Commands.PublishSupportNotice.PublishSupportNoticeCommand(), ct);
            }
            catch (OperationCanceledException)when (ct.IsCancellationRequested)
            {
                return;
            }
            catch
            {
                log.LogWarning("Support workflow cycle failed; committed notices remain available for retry.");
            }

            try
            {
                await Task.Delay(TimeSpan.FromSeconds(5), ct);
            }
            catch (OperationCanceledException)when (ct.IsCancellationRequested)
            {
                return;
            }
        }
    }
}
