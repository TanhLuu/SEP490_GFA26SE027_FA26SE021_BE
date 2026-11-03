using System.Net.Http.Json;
using System.Text.Json;
using BizConnect.B2BNetworking.Application.Features.Meetings;
using BizConnect.B2BNetworking.Domain.Entities;
using BizConnect.B2BNetworking.Domain.Rules;
using BizConnect.B2BNetworking.Domain.Enums;
using BizConnect.B2BNetworking.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace BizConnect.B2BNetworking.Infrastructure.Messaging;

public sealed record B2BNotice(Guid EventId, string TopicCode, Guid? TenantId, string Title, string Body,
    string ObjectType, Guid ObjectId, IReadOnlyList<Guid> RecipientAccountIds);

public sealed class B2BNotificationSender(HttpClient client, IConfiguration configuration, IHostEnvironment environment)
{
    public async Task SendAsync(B2BNotice notice, CancellationToken ct)
    {
        if (!Uri.TryCreate(configuration["NotificationInApp:BaseUrl"], UriKind.Absolute, out var root) ||
            root.Scheme != "https" && !(environment.IsDevelopment() && root.Scheme == "http" && root.IsLoopback) ||
            root.AbsolutePath != "/" || !string.IsNullOrEmpty(root.Query) || !string.IsNullOrEmpty(root.UserInfo))
            throw new InvalidOperationException("B2B notification destination is not configured.");
        var key = configuration["NotificationInApp:KeyId"];
        var credential = configuration["NotificationInApp:Credential"];
        if (string.IsNullOrWhiteSpace(key) || credential is not { Length: >= 32 and <= 512 })
            throw new InvalidOperationException("B2B notification credential is not configured.");
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(root, "api/internal/notifications/in-app"));
        request.Headers.Add("X-B2B-Delivery-KeyId", key);
        request.Headers.Add("X-B2B-Delivery-Credential", credential);
        request.Content = JsonContent.Create(notice);
        using var response = await client.SendAsync(request, ct);
        response.EnsureSuccessStatusCode();
    }
}

/// <summary>Claim briefly, deliver outside the transaction, and retry with Notification's EventId deduplication.</summary>
public sealed class B2BNotificationDispatcher(B2BNetworkingDbContext db, ICompanyRepresentativeDirectory representatives,
    B2BNotificationSender sender)
{
    public static readonly string[] EventTypes = [
        "BizConnect.B2BNetworking.ConnectionRequested.v1", "BizConnect.B2BNetworking.ConnectionConnected.v1",
        "BizConnect.B2BNetworking.ConnectionDeclined.v1", "BizConnect.B2BNetworking.ConnectionClosed.v1",
        "BizConnect.B2BNetworking.ConnectionBlocked.v1", "BizConnect.B2BNetworking.ConnectionUnblocked.v1", "BizConnect.B2BNetworking.BusinessIntroductionSent.v1",
        "BizConnect.B2BNetworking.BusinessIntroductionResponded.v1", "BizConnect.B2BNetworking.B2BMessageSent.v1",
        "BizConnect.B2BNetworking.MeetingProposed.v1", "BizConnect.B2BNetworking.MeetingConfirmed.v1",
        "BizConnect.B2BNetworking.MeetingRescheduled.v1", "BizConnect.B2BNetworking.MeetingCancelled.v1",
        "BizConnect.B2BNetworking.MeetingCompleted.v1", "BizConnect.B2BNetworking.MeetingDeclined.v1"
    ];

    public async Task<bool> DispatchOneAsync(CancellationToken ct)
    {
        var now = DateTimeOffset.UtcNow;
        OutboxMessage? message;
        await using (var tx = await db.Database.BeginTransactionAsync(ct))
        {
            message = await db.Outbox.FromSqlInterpolated($"""
                SELECT * FROM "OutboxMessage" WHERE "EventType" = ANY({EventTypes})
                AND ("Status" = 'PENDING' OR ("Status" = 'FAILED' AND "NextDeliveryAttemptAt" <= {now})
                    OR ("Status" = 'PROCESSING' AND "DeliveryLeaseUntil" <= {now}))
                ORDER BY "OccurredAt", "EventId" LIMIT 1 FOR UPDATE SKIP LOCKED
                """).SingleOrDefaultAsync(ct);
            if (message is null) return false;
            message.Status = OutboxStatus.PROCESSING;
            message.DeliveryClaimId = Guid.NewGuid(); message.DeliveryLeaseUntil = now.AddMinutes(2);
            await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
        }
        var delivered = false;
        try { await DeliverAsync(message, ct); delivered = true; }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch { /* Persist a safe error code; no payload, credential or provider message in logs. */ }
        var target = db.Outbox.Where(x => x.EventId == message.EventId && x.DeliveryClaimId == message.DeliveryClaimId);
        if (delivered)
            await target.ExecuteUpdateAsync(set => set.SetProperty(x => x.Status, OutboxStatus.PUBLISHED)
                .SetProperty(x => x.PublishedAt, DateTimeOffset.UtcNow).SetProperty(x => x.LastError, (string?)null)
                .SetProperty(x => x.DeliveryClaimId, (Guid?)null).SetProperty(x => x.DeliveryLeaseUntil, (DateTimeOffset?)null)
                .SetProperty(x => x.NextDeliveryAttemptAt, (DateTimeOffset?)null), ct);
        else
        {
            DateTimeOffset? retry = message.RetryCount >= 9 ? null : DateTimeOffset.UtcNow.AddSeconds(Math.Min(900, 5 * Math.Pow(2, message.RetryCount)));
            await target.ExecuteUpdateAsync(set => set.SetProperty(x => x.Status, OutboxStatus.FAILED).SetProperty(x => x.RetryCount, x => x.RetryCount + 1)
                .SetProperty(x => x.LastError, "B2B_NOTIFICATION_DELIVERY_FAILED").SetProperty(x => x.NextDeliveryAttemptAt, retry)
                .SetProperty(x => x.DeliveryClaimId, (Guid?)null).SetProperty(x => x.DeliveryLeaseUntil, (DateTimeOffset?)null), ct);
        }
        db.ChangeTracker.Clear();
        return true;
    }

    public async Task DeliverAsync(OutboxMessage message, CancellationToken ct)
    {
        // Consume private lifecycle events without producing inbox, email or push notifications.
        if (message.EventType is "BizConnect.B2BNetworking.ConnectionBlocked.v1" or "BizConnect.B2BNetworking.ConnectionUnblocked.v1") return;
        if (message.PayloadVersion != 1 || message.AggregateId is not { } id) throw new InvalidOperationException("Invalid B2B fact.");
        var objectType = "B2B_CONNECTION"; Guid objectId = id;
        Guid[] companies; string topic, title;
        if (message.AggregateType == "Meeting")
        {
            var meeting = await db.Meetings.AsNoTracking().SingleAsync(x => x.MeetingId == id, ct);
            companies = await db.MeetingParticipants.AsNoTracking().Where(x => x.MeetingId == id).Select(x => x.CompanyId).Distinct().ToArrayAsync(ct);
            (topic, title) = ("B2B_MEETING_UPDATED", "Lịch hẹn giao thương được cập nhật");
            objectType = "B2B_MEETING"; objectId = meeting.MeetingId;
        }
        else if (message.AggregateType == "Message")
        {
            using var payload = JsonDocument.Parse(message.Payload);
            var fact = payload.RootElement;
            var conversationId = fact.GetProperty("ConversationId").GetGuid();
            objectId = await db.Conversations.Where(x => x.ConversationId == conversationId).Select(x => x.ConnectionId).SingleAsync(ct);
            companies = [fact.GetProperty("RecipientCompanyId").GetGuid()];
            (topic, title) = ("B2B_MESSAGE", "Bạn có tin nhắn giao thương mới");
        }
        else if (message.AggregateType == "BusinessIntroduction")
        {
            var introduction = await db.BusinessIntroductions.AsNoTracking().SingleAsync(x => x.IntroductionId == id, ct);
            companies = message.EventType.EndsWith("Sent.v1", StringComparison.Ordinal) ? [introduction.ToCompanyId] : [introduction.FromCompanyId];
            (topic, title) = ("B2B_INTRODUCTION", "Lời giới thiệu doanh nghiệp được cập nhật");
            objectType = "B2B_INTRODUCTION";
        }
        else
        {
            var connection = await db.Connections.AsNoTracking().SingleAsync(x => x.ConnectionId == id, ct);
            // An older invitation/connection notification must not announce a now-unavailable pair.
            if (connection.Status == ConnectionStatus.BLOCKED) return;
            if (message.EventType == "BizConnect.B2BNetworking.ConnectionClosed.v1")
            {
                // Compatibility for queued events written before Unblocked had its own event type.
                var previous = await db.ConnectionHistories.AsNoTracking()
                    .Where(h => h.ConnectionId == id && h.ToStatus == ConnectionStatus.CLOSED && h.OccurredAt <= message.OccurredAt)
                    .OrderByDescending(h => h.OccurredAt).ThenByDescending(h => h.ConnectionHistoryId)
                    .Select(h => h.FromStatus).FirstOrDefaultAsync(ct);
                if (previous == ConnectionStatus.BLOCKED) return;
            }
            using var payload = JsonDocument.Parse(message.Payload);
            var requester = payload.RootElement.TryGetProperty("RequestedByCompanyId", out var property) ? property.GetGuid() : connection.RequestedByCompanyId;
            companies = message.EventType.EndsWith("Requested.v1", StringComparison.Ordinal)
                ? [requester == connection.CompanyAId ? connection.CompanyBId : connection.CompanyAId]
                : [connection.CompanyAId, connection.CompanyBId];
            (topic, title) = ("B2B_CONNECTION_UPDATED", message.EventType.EndsWith("Requested.v1", StringComparison.Ordinal) ? "Bạn nhận được lời mời kết nối doanh nghiệp" : "Kết nối doanh nghiệp được cập nhật");
        }
        var recipients = new List<Guid>();
        foreach (var company in companies.Distinct())
            recipients.AddRange((await representatives.GetAsync(company, ct)).Select(x => x.AccountId));
        if (recipients.Count == 0) return;
        // No chat body, meeting URL, dossier or financial information enters a notification.
        await sender.SendAsync(new(message.EventId, topic, null, title,
            "Mở mục Giao thương để xem và phản hồi. Chỉ người có quyền tham gia mới xem được nội dung chi tiết.",
            objectType, objectId, recipients.Distinct().ToArray()), ct);
    }
}

public sealed class B2BNotificationWorker(IServiceScopeFactory scopes, ILogger<B2BNotificationWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = scopes.CreateScope();
                var dispatcher = scope.ServiceProvider.GetRequiredService<B2BNotificationDispatcher>();
                for (var i = 0; i < 20 && await dispatcher.DispatchOneAsync(stoppingToken); i++) { }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch { logger.LogWarning("B2B notification delivery will retry."); }
            try { await Task.Delay(TimeSpan.FromSeconds(15), stoppingToken); }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
        }
    }
}
