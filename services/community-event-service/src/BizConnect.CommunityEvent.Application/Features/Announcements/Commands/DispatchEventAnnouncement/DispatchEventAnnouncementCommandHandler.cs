using BizConnect.CommunityEvent.Domain.Rules;
using System.Text.Json;
using System.Security.Cryptography;
using System.Text;
using System.Globalization;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.IntegrationEvents;
using BizConnect.CommunityEvent.Application.Features.Events;
using BizConnect.CommunityEvent.Application.Features.Content;
using BizConnect.CommunityEvent.Application.Features.Surveys;
using BizConnect.CommunityEvent.Application.Features.Voting;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Events;
using BizConnect.CommunityEvent.Domain.Integration;
using MediatR;
using BizConnect.CommunityEvent.Application.Features.Announcements;

namespace BizConnect.CommunityEvent.Application.Features.Announcements.Commands.DispatchEventAnnouncement;
public sealed class DispatchEventAnnouncementCommandHandler(IAnnouncementDeliveryStore delivery, IEventAnnouncementClient client, TimeProvider clock) : IRequestHandler<DispatchEventAnnouncementCommand, bool>
{
    public Task<bool> Handle(DispatchEventAnnouncementCommand command, CancellationToken ct) => delivery.WithEventAnnouncementAsync(clock.GetUtcNow(), 8, async message =>
    {
        if (message is null)
            return false;
        try
        {
            await DeliverAsync(message, ct);
            OutboxMessageRules.MarkPublished(message, clock.GetUtcNow());
        }
        catch (OperationCanceledException)when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (NotificationBrokerUnavailableException)
        {
            OutboxMessageRules.ScheduleRetry(message, "NOTIFICATION_BROKER_UNAVAILABLE", clock.GetUtcNow());
        }
        catch (Exception error)
        {
            OutboxMessageRules.MarkFailed(message, error is AnnouncementDeliveryException failure ? failure.Code : "EVENT_ANNOUNCEMENT_FAILED");
        }

        return true;
    }, ct);
    private async Task DeliverAsync(OutboxMessage message, CancellationToken ct)
    {
        var fact = JsonSerializer.Deserialize<EventAnnouncements.PublishedFact>(message.Payload) ?? throw new AnnouncementDeliveryException("INVALID_EVENT_ANNOUNCEMENT");
        if (fact.EventId == Guid.Empty || fact.TenantId == Guid.Empty || string.IsNullOrWhiteSpace(fact.Title))
            throw new AnnouncementDeliveryException("INVALID_EVENT_ANNOUNCEMENT");
        var accounts = await client.MemberOwnersAsync(fact.TenantId, ct);
        if (accounts.Count == 0)
            return;
        var startsAt = fact.StartsAt.ToOffset(TimeSpan.FromHours(7)).ToString("HH:mm 'ngày' dd/MM/yyyy", CultureInfo.InvariantCulture);
        var where = string.IsNullOrWhiteSpace(fact.VenueName) ? "" : $" tại {fact.VenueName}";
        var title = Clip("Sự kiện mới: " + fact.Title, 300);
        var body = Clip($"{fact.Title} diễn ra lúc {startsAt}{where}. Mở BizConnect để xem chi tiết và đăng ký tham dự.", 2000);
        var batches = accounts.Chunk(1000).ToArray();
        for (var i = 0; i < batches.Length; i++)
            await client.NotifyAsync(BatchId(message.EventId, i), fact, title, body, batches[i], ct);
    }

    private static Guid BatchId(Guid outboxEvent, int batch)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes($"community-event-announcement:{outboxEvent:D}:{batch}"));
        hash[6] = (byte)((hash[6] & 0x0F) | 0x50);
        hash[8] = (byte)((hash[8] & 0x3F) | 0x80);
        return new Guid(hash.AsSpan(0, 16));
    }

    private static string Clip(string value, int max) => value.Length <= max ? value : value[..(max - 1)] + "…";
}
