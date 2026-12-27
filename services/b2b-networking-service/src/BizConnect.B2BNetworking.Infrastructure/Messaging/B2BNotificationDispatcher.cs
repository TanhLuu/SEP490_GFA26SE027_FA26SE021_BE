using System.Net.Http.Json;
using System.Text.Json;
using BizConnect.Http;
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
        if (!TrustedEndpoint.TryResolve(configuration["NotificationInApp:BaseUrl"], null, new TrustedEndpointOptions
            {
                RequireAllowedAuthority = false,
                RejectFragment = false,
                AllowLocalHttp = true,
                IsDevelopment = environment.IsDevelopment()
            }, out var root))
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
    B2BNotificationSender delivery)
{
    public static readonly string[] EventTypes = [
        "BizConnect.B2BNetworking.ConnectionRequested.v1", "BizConnect.B2BNetworking.ConnectionConnected.v1",
        "BizConnect.B2BNetworking.ConnectionDeclined.v1", "BizConnect.B2BNetworking.ConnectionClosed.v1",
        "BizConnect.B2BNetworking.ConnectionBlocked.v1", "BizConnect.B2BNetworking.ConnectionUnblocked.v1", "BizConnect.B2BNetworking.BusinessIntroductionSent.v1",
        "BizConnect.B2BNetworking.BusinessIntroductionResponded.v1", "BizConnect.B2BNetworking.B2BMessageSent.v1",
        "BizConnect.B2BNetworking.MeetingProposed.v1", "BizConnect.B2BNetworking.MeetingConfirmed.v1",
        "BizConnect.B2BNetworking.MeetingRescheduled.v1", "BizConnect.B2BNetworking.MeetingCancelled.v1", "BizConnect.B2BNetworking.MeetingDeclined.v1",
        "BizConnect.B2BNetworking.MeetingCompleted.v1"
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
        Guid[] companies; string topic, title, body;
        if (message.AggregateType == "Meeting")
        {
            var meeting = await db.Meetings.AsNoTracking().SingleAsync(x => x.MeetingId == id, ct);
            companies = await db.MeetingParticipants.AsNoTracking().Where(x => x.MeetingId == id).Select(x => x.CompanyId).Distinct().ToArrayAsync(ct);
            var names = await NamesAsync(companies, ct);
            body = $"Lịch hẹn giữa {string.Join(" và ", companies.Order().Select(x => names[x]))}, lúc {meeting.StartsAt.ToOffset(TimeSpan.FromHours(7)):HH:mm 'ngày' dd/MM/yyyy}.";
            (topic, title) = ("B2B_MEETING_UPDATED", message.EventType switch
            {
                "BizConnect.B2BNetworking.MeetingProposed.v1" => "Lịch hẹn giao thương mới chờ xác nhận",
                "BizConnect.B2BNetworking.MeetingConfirmed.v1" => "Lịch hẹn giao thương đã được xác nhận",
                "BizConnect.B2BNetworking.MeetingRescheduled.v1" => "Lịch hẹn giao thương đổi giờ, chờ xác nhận lại",
                "BizConnect.B2BNetworking.MeetingCompleted.v1" => "Lịch hẹn giao thương đã hoàn thành",
                "BizConnect.B2BNetworking.MeetingCancelled.v1" => "Lịch hẹn giao thương đã bị hủy",
                "BizConnect.B2BNetworking.MeetingDeclined.v1" => "Lời mời lịch hẹn giao thương đã bị từ chối",
                _ => "Lịch hẹn giao thương được cập nhật"
            });
            objectType = "B2B_MEETING"; objectId = meeting.MeetingId;
        }
        else if (message.AggregateType == "Message")
        {
            using var payload = JsonDocument.Parse(message.Payload);
            var fact = payload.RootElement;
            var conversationId = fact.GetProperty("ConversationId").GetGuid();
            objectId = await db.Conversations.Where(x => x.ConversationId == conversationId).Select(x => x.ConnectionId).SingleAsync(ct);
            companies = [fact.GetProperty("RecipientCompanyId").GetGuid()];
            var sender = fact.GetProperty("SenderCompanyId").GetGuid();
            (topic, title, body) = ("B2B_MESSAGE", $"Tin nhắn mới từ {(await NamesAsync([sender], ct))[sender]}", "Mở cuộc trò chuyện để xem và trả lời.");
        }
        else if (message.AggregateType == "BusinessIntroduction")
        {
            var introduction = await db.BusinessIntroductions.AsNoTracking().SingleAsync(x => x.IntroductionId == id, ct);
            companies = message.EventType.EndsWith("Sent.v1", StringComparison.Ordinal) ? [introduction.ToCompanyId] : [introduction.FromCompanyId];
            var names = await NamesAsync([introduction.FromCompanyId, introduction.ToCompanyId], ct);
            var (from, to) = (names[introduction.FromCompanyId], names[introduction.ToCompanyId]);
            topic = "B2B_INTRODUCTION";
            (title, body) = message.EventType.EndsWith("Sent.v1", StringComparison.Ordinal)
                ? ($"Bạn được giới thiệu với {from}", "Mở mục Giới thiệu để đồng ý hoặc từ chối.")
                : introduction.Status == IntroductionStatus.ACCEPTED
                    ? ($"{to} đã đồng ý lời giới thiệu", "Mở mục Giới thiệu để gửi lời mời kết nối.")
                    : ($"{to} đã từ chối lời giới thiệu", "Bạn vẫn có thể tìm đối tác khác trong danh bạ hội viên.");
            objectType = "B2B_INTRODUCTION";
        }
        else
        {
            var connection = await db.Connections.AsNoTracking().SingleAsync(x => x.ConnectionId == id, ct);
            // An older invitation/connection notification must not announce a now-unavailable pair.
            if (connection.Status == ConnectionStatus.BLOCKED) return;
            using var payload = JsonDocument.Parse(message.Payload);
            var invitation = message.EventType.EndsWith("Requested.v1", StringComparison.Ordinal);
            if (invitation && (connection.Status != ConnectionStatus.PENDING ||
                !payload.RootElement.TryGetProperty("Version", out var version) ||
                !version.TryGetInt64(out var sentVersion) || sentVersion != connection.Version)) return;
            var requester = payload.RootElement.TryGetProperty("RequestedByCompanyId", out var property) ? property.GetGuid() : connection.RequestedByCompanyId;
            companies = invitation
                ? [requester == connection.CompanyAId ? connection.CompanyBId : connection.CompanyAId]
                : [connection.CompanyAId, connection.CompanyBId];
            var names = await NamesAsync([connection.CompanyAId, connection.CompanyBId], ct);
            var (sender, invited) = requester == connection.CompanyBId
                ? (names[connection.CompanyBId], names[connection.CompanyAId])
                : (names[connection.CompanyAId], names[connection.CompanyBId]);
            topic = "B2B_CONNECTION_UPDATED";
            // Both companies read the same sentence, so it names who did what instead of saying "you".
            (title, body) = message.EventType switch
            {
                "BizConnect.B2BNetworking.ConnectionRequested.v1" =>
                    ($"{sender} mời bạn kết nối", "Mở lời mời để chấp nhận hoặc từ chối."),
                "BizConnect.B2BNetworking.ConnectionConnected.v1" =>
                    ("Lời mời kết nối đã được chấp nhận", $"{invited} đã chấp nhận lời mời của {sender}. Hai bên có thể nhắn tin và đặt lịch hẹn."),
                "BizConnect.B2BNetworking.ConnectionDeclined.v1" =>
                    ("Lời mời kết nối đã bị từ chối", $"{invited} đã từ chối lời mời của {sender}."),
                _ when payload.RootElement.TryGetProperty("Status", out var state) && state.GetString() == nameof(ConnectionStatus.CANCELLED) =>
                    ("Lời mời kết nối đã được thu hồi", $"{sender} đã thu hồi lời mời gửi {invited}."),
                _ => ("Kết nối đã kết thúc", $"Kết nối giữa {sender} và {invited} đã kết thúc. Tin nhắn cũ vẫn được giữ.")
            };
        }
        var recipients = new List<Guid>();
        foreach (var company in companies.Distinct())
            recipients.AddRange((await representatives.GetAsync(company, ct)).Select(x => x.AccountId));
        if (recipients.Count == 0) return;
        // Company names, the kind of change and a meeting time only: no chat body, meeting URL, dossier or financial information.
        await delivery.SendAsync(new(message.EventId, topic, null, title, body, objectType, objectId, recipients.Distinct().ToArray()), ct);
    }

    private async Task<Dictionary<Guid, string>> NamesAsync(Guid[] companies, CancellationToken ct)
    {
        var names = await db.Companies.AsNoTracking().Where(x => companies.Contains(x.CompanyId))
            .ToDictionaryAsync(x => x.CompanyId, x => x.DisplayName, ct);
        // Notification refuses control characters and long titles; a name must never make the notice undeliverable.
        return companies.Distinct().ToDictionary(x => x, x =>
        {
            var name = new string(names.GetValueOrDefault(x, "").Select(c => char.IsControl(c) ? ' ' : c).ToArray()).Trim();
            return name.Length == 0 ? "Doanh nghiệp đối tác" : name.Length <= 120 ? name : name[..119].TrimEnd() + "…";
        });
    }
}

public sealed class B2BNotificationWorker(IServiceScopeFactory scopes, ILogger<B2BNotificationWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            // A chat message should ring the other phone within seconds; a failing cycle waits longer.
            var pause = TimeSpan.FromSeconds(2);
            try
            {
                using var scope = scopes.CreateScope();
                var dispatcher = scope.ServiceProvider.GetRequiredService<B2BNotificationDispatcher>();
                for (var i = 0; i < 20 && await dispatcher.DispatchOneAsync(stoppingToken); i++) { }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch { logger.LogWarning("B2B notification delivery will retry."); pause = TimeSpan.FromSeconds(15); }
            try { await Task.Delay(pause, stoppingToken); }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
        }
    }
}
