using BizConnect.CommunityEvent.Domain;
using System.Globalization;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using BizConnect.CommunityEvent.Application.Events;
using BizConnect.CommunityEvent.Domain.Integration;
using BizConnect.CommunityEvent.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using BizConnect.Tenancy;

namespace BizConnect.CommunityEvent.API.Integration;

/// <summary>
/// Delivers "event published" facts as in-app notifications to the Business Owners of ACTIVE member companies.
/// Recipients come from Company (service token bound to the event's tenant); Notification deduplicates each batch
/// by a deterministic event id, so a retry after an uncertain response never notifies twice.
/// </summary>
public sealed class EventAnnouncementDispatcher(CommunityEventDbContext db, CommunityPrivateClient tokens,
    IHttpClientFactory clients, IConfiguration config, IHostEnvironment environment, TimeProvider clock, NotificationBrokerPublisher? broker = null)
{
    public const int MaxAttempts = 8;
    private const int BatchSize = 1000;

    public async Task<bool> DispatchOneAsync(CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        // Cumulative backoff from creation: attempt n waits 10s * (2^n - 1). The row lock spans the delivery.
        var message = await db.OutboxMessages.FromSqlInterpolated($"""
            SELECT * FROM outbox_messages WHERE event_type = {EventAnnouncements.Published}
            AND (status = {OutboxStatus.PENDING.ToString()} OR (status = {OutboxStatus.FAILED.ToString()} AND (
                 (last_error = 'NOTIFICATION_BROKER_UNAVAILABLE' AND next_attempt_at <= {now}) OR
                 (last_error IS DISTINCT FROM 'NOTIFICATION_BROKER_UNAVAILABLE' AND retry_count < {MaxAttempts}
                 AND occurred_at + make_interval(secs => 10 * (power(2, retry_count) - 1)) <= {now}))))
            ORDER BY occurred_at, event_id LIMIT 1 FOR UPDATE SKIP LOCKED
            """).SingleOrDefaultAsync(ct);
        if (message is null) return false;
        try
        {
            await DeliverAsync(message, ct);
            message.MarkPublished(clock.GetUtcNow());
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (NotificationBrokerUnavailableException) { message.ScheduleRetry("NOTIFICATION_BROKER_UNAVAILABLE", clock.GetUtcNow()); }
        catch (Exception error) { message.MarkFailed(error is AnnouncementFailure failure ? failure.Code : "EVENT_ANNOUNCEMENT_FAILED"); }
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return true;
    }

    private sealed class AnnouncementFailure(string code) : Exception(code) { public string Code { get; } = code; }

    private async Task DeliverAsync(OutboxMessage message, CancellationToken ct)
    {
        var fact = JsonSerializer.Deserialize<EventAnnouncements.PublishedFact>(message.Payload)
            ?? throw new AnnouncementFailure("INVALID_EVENT_ANNOUNCEMENT");
        if (fact.EventId == Guid.Empty || fact.TenantId == Guid.Empty || string.IsNullOrWhiteSpace(fact.Title))
            throw new AnnouncementFailure("INVALID_EVENT_ANNOUNCEMENT");
        var accounts = await MemberOwnersAsync(fact.TenantId, ct);
        if (accounts.Count == 0) return;
        var startsAt = fact.StartsAt.ToOffset(TimeSpan.FromHours(7)).ToString("HH:mm 'ngày' dd/MM/yyyy", CultureInfo.InvariantCulture);
        var where = string.IsNullOrWhiteSpace(fact.VenueName) ? "" : $" tại {fact.VenueName}";
        var title = Clip("Sự kiện mới: " + fact.Title, 300);
        var body = Clip($"{fact.Title} diễn ra lúc {startsAt}{where}. Mở BizConnect để xem chi tiết và đăng ký tham dự.", 2000);
        var batches = accounts.Chunk(BatchSize).ToArray();
        for (var i = 0; i < batches.Length; i++)
            await NotifyAsync(BatchId(message.EventId, i), fact, title, body, batches[i], ct);
    }

    private async Task<IReadOnlyList<Guid>> MemberOwnersAsync(Guid tenant, CancellationToken ct)
    {
        var endpoint = CommunityHttp.Endpoint(config, environment, "CompanyMembership");
        var http = clients.CreateClient(nameof(EventAnnouncementDispatcher));
        var accounts = new List<Guid>();
        for (var page = 1; page <= 100; page++)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get,
                new Uri(endpoint, $"api/internal/community/tenants/{tenant:D}/member-owner-accounts?page={page}"));
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", tokens.CreateMachineToken(tenant, "company-membership-service"));
            request.Headers.Add("X-Correlation-Id", Guid.NewGuid().ToString("D"));
            using var json = await CommunityHttp.JsonAsync(http, request, ct, maxBytes: 524288)
                ?? throw new AnnouncementFailure("COMPANY_MEMBER_LOOKUP_UNAVAILABLE");
            var root = json.RootElement;
            if (root.GetProperty("tenantId").GetGuid() != tenant) throw new AnnouncementFailure("COMPANY_MEMBER_LOOKUP_INVALID");
            accounts.AddRange(root.GetProperty("accountIds").EnumerateArray().Select(x => x.GetGuid()));
            if (!root.GetProperty("hasMore").GetBoolean()) break;
        }
        return accounts.Where(x => x != Guid.Empty).Distinct().ToArray();
    }

    private async Task NotifyAsync(Guid eventId, EventAnnouncements.PublishedFact fact, string title, string body, Guid[] recipients, CancellationToken ct)
    {
        if (broker is not null && await broker.TryPublishAsync(eventId,fact.TenantId,"IN_APP",new {
            eventId,topicCode="EVENT_PUBLISHED",tenantId=fact.TenantId,title,body,
            objectType="EVENT",objectId=fact.EventId,recipientAccountIds=recipients },ct)) return;
        var key = config["NotificationInApp:KeyId"]; var credential = config["NotificationInApp:Credential"];
        var authority = config["NotificationInApp:AllowedAuthority"];
        if (string.IsNullOrWhiteSpace(authority) || !Uri.TryCreate(config["NotificationInApp:BaseUrl"], UriKind.Absolute, out var uri) ||
            uri.Scheme != "https" || !string.Equals(uri.Authority, authority, StringComparison.OrdinalIgnoreCase) || uri.AbsolutePath != "/" ||
            key is not { Length: > 0 and <= 50 } || credential is not { Length: >= 32 and <= 512 } || credential.Any(char.IsWhiteSpace))
            throw new AnnouncementFailure("NOTIFICATION_NOT_CONFIGURED");
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(uri, "/api/internal/notifications/in-app"));
        request.Headers.Add("X-Community-Delivery-KeyId", key); request.Headers.Add("X-Community-Delivery-Credential", credential);
        request.Headers.Add("X-Correlation-ID", eventId.ToString("D"));
        request.Content = JsonContent.Create(new
        {
            eventId, topicCode = "EVENT_PUBLISHED", tenantId = fact.TenantId, title, body,
            objectType = "EVENT", objectId = fact.EventId, recipientAccountIds = recipients
        });
        try
        {
            using var response = await clients.CreateClient(nameof(EventAnnouncementDispatcher)).SendAsync(request, ct);
            if (!response.IsSuccessStatusCode) throw new AnnouncementFailure("NOTIFICATION_REJECTED_" + (int)response.StatusCode);
        }
        catch (HttpRequestException) { throw new AnnouncementFailure("NOTIFICATION_UNAVAILABLE"); }
        catch (TaskCanceledException) when (!ct.IsCancellationRequested) { throw new AnnouncementFailure("NOTIFICATION_TIMEOUT"); }
    }

    private static Guid BatchId(Guid outboxEvent, int batch)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes($"community-event-announcement:{outboxEvent:D}:{batch}"));
        hash[6] = (byte)((hash[6] & 0x0F) | 0x50); hash[8] = (byte)((hash[8] & 0x3F) | 0x80);
        return new Guid(hash.AsSpan(0, 16));
    }

    private static string Clip(string value, int max) => value.Length <= max ? value : value[..(max - 1)] + "…";
}

public sealed class EventAnnouncementWorker(IServiceScopeFactory scopes, IConfiguration configuration, TenantWorkScopes tenants,
    ILogger<EventAnnouncementWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Runs only when the Community → Notification producer edge is configured.
        if (string.IsNullOrWhiteSpace(configuration["NotificationInApp:BaseUrl"]) && !configuration.GetValue("NotificationBroker:Enabled",false)) return;
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await tenants.ForEachAsync(async _ =>
                {
                    for (var i = 0; i < 20; i++)
                    {
                        await using var scope = scopes.CreateAsyncScope();
                        if (!await scope.ServiceProvider.GetRequiredService<EventAnnouncementDispatcher>().DispatchOneAsync(stoppingToken)) break;
                    }
                }, () => logger.LogWarning("Event announcement cycle failed for one association; durable outbox delivery will retry."), stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception) { logger.LogWarning("Event announcement cycle failed; durable outbox delivery will retry."); }
            try { await Task.Delay(TimeSpan.FromSeconds(10), stoppingToken); }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
        }
    }
}
