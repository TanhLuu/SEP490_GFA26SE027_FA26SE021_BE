using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Announcements;
using BizConnect.CommunityEvent.Application.IntegrationEvents;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Events;
using BizConnect.CommunityEvent.Domain.Integration;
using BizConnect.CommunityEvent.Domain.Rules;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Announcements.Commands.DispatchEventAnnouncement;
/// <summary>
/// Tells member Business Owners that an event was published, or that its registration opened. The first step fixes the
/// recipient list of every batch; each batch is then sent on its own with an id that Notification accepts once, so a
/// failure half-way neither skips nor repeats anyone when the membership changes meanwhile. What is said comes from the
/// event as it is when the batch leaves, and an invitation nobody can act on any more is dropped.
/// </summary>
public sealed class DispatchEventAnnouncementCommandHandler(IAnnouncementDeliveryStore delivery, IAnnouncementObjectStore objects, IEventAnnouncementClient client,
    IOutboxStore outbox, ICommunityPackagePolicy tenants, TimeProvider clock) : IRequestHandler<DispatchEventAnnouncementCommand, bool>
{
    private const int BatchSize = 1000;

    public Task<bool> Handle(DispatchEventAnnouncementCommand command, CancellationToken ct) => delivery.WithEventAnnouncementAsync(clock.GetUtcNow(), async message =>
    {
        if (message is null)
            return false;
        try
        {
            if (!await SettledAsync(message, ct))
                OutboxMessageRules.MarkPublished(message, clock.GetUtcNow());
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception error)
        {
            var code = error switch
            {
                AnnouncementDeliveryException failure => failure.Code,
                NotificationBrokerUnavailableException => "NOTIFICATION_BROKER_UNAVAILABLE",
                JsonException => EventAnnouncements.Invalid,
                _ => "EVENT_ANNOUNCEMENT_FAILED"
            };
            OutboxMessageRules.ScheduleRetry(message, code, clock.GetUtcNow());
        }

        return true;
    }, ct);

    /// <returns>True when nothing was sent and the message is already dropped or put off.</returns>
    private async Task<bool> SettledAsync(OutboxMessage message, CancellationToken ct)
    {
        var fact = JsonSerializer.Deserialize<EventAnnouncements.PublishedFact>(message.Payload) ?? throw new AnnouncementDeliveryException(EventAnnouncements.Invalid);
        if (fact.EventId == Guid.Empty || fact.TenantId == Guid.Empty || string.IsNullOrWhiteSpace(fact.Title))
            throw new AnnouncementDeliveryException(EventAnnouncements.Invalid);
        var opening = message.EventType == EventAnnouncements.RegistrationOpened;
        var reach = await MemberInvitations.ReachAsync(tenants, fact.TenantId, message.OccurredAt, ct);
        var recipients = fact.Recipients;
        // The batch has waited: whoever left the association meanwhile is no longer invited. Nobody is added, so nobody is told twice.
        if (recipients is not null && message.LastError is not null && reach == MemberReach.Open)
            recipients = recipients.Intersect(await client.MemberOwnersAsync(fact.TenantId, ct)).ToArray();
        // Read last, right before anything leaves: the event may have been cancelled, moved or closed since the message was written.
        var e = await objects.EventAsync(fact.TenantId, fact.EventId, ct);
        if (e is null || MemberInvitations.Settled(message, !EventRules.AcceptsOrWillAcceptRegistrations(e, clock.GetUtcNow()) || opening && e.Status != EventStatus.OPEN, reach, clock.GetUtcNow()))
            return e is not null;
        if (recipients is null)
        {
            await SplitAsync(message, fact, opening, ct);
            return false;
        }

        if (recipients.Length == 0)
            return false;

        var open = EventRules.RegistrationOpen(e, clock.GetUtcNow());
        var (title, body) = Text(e, opening, open);
        // An earlier attempt may have reached Notification with the opening time still ahead. Saying "open now" is then
        // different news under its own id, and reaches the recipients whether or not that attempt did.
        var id = !opening && open && fact.RegistrationOpensAt is not null ? DerivedId($"community-event-announcement:{message.EventId:D}:open") : message.EventId;
        await client.NotifyAsync(id, fact, title, body, recipients, ct);
        if (open)
            message.Payload = EventAnnouncements.Payload(fact with { ToldOpen = true });
        return false;
    }

    private async Task SplitAsync(OutboxMessage message, EventAnnouncements.PublishedFact fact, bool opening, CancellationToken ct)
    {
        IEnumerable<Guid> told = [];
        if (opening)
        {
            var publications = await delivery.LockPublicationsAsync(fact.EventId, ct);
            var facts = publications.Where(m => m.LastError != EventAnnouncements.Invalid)
                .Select(m => (Sent: m.Status == OutboxStatus.PUBLISHED, Fact: JsonSerializer.Deserialize<EventAnnouncements.PublishedFact>(m.Payload)!)).ToArray();
            // The publication has not gone out yet: it will say itself that registration is open.
            if (facts.Any(p => !p.Sent && p.Fact.Recipients is null))
                return;
            told = facts.Where(p => p.Fact.Recipients is not null && (!p.Sent || p.Fact.ToldOpen)).SelectMany(p => p.Fact.Recipients!);
        }

        var accounts = (await client.MemberOwnersAsync(fact.TenantId, ct)).Except(told).ToArray();
        var now = clock.GetUtcNow();
        foreach (var (batch, i) in accounts.Chunk(BatchSize).Select((batch, i) => (batch, i)))
            outbox.Append(EventAnnouncements.BatchMessage(DerivedId($"community-event-announcement:{message.EventId:D}:{i}"), message.EventType, fact, batch, now));
    }

    private static (string Title, string Body) Text(Event e, bool opening, bool open)
    {
        var where = e.EventFormat == EventFormat.ONLINE ? " (trực tuyến)" : string.IsNullOrWhiteSpace(e.VenueName) ? "" : $" tại {e.VenueName}";
        var about = $"{e.Title} diễn ra lúc {VietnamTime(e.StartsAt)}{where}.";
        var next = open ? "Mở BizConnect để xem chi tiết và đăng ký tham dự."
            : e.RegistrationOpensAt is { } opensAt ? $"Đăng ký mở lúc {VietnamTime(opensAt)}. Mở BizConnect để xem chi tiết."
            : "Mở BizConnect để xem chi tiết.";
        return (Clip((opening ? "Đã mở đăng ký: " : "Sự kiện mới: ") + e.Title, 300), Clip($"{about} {next}", 2000));
    }

    private static string VietnamTime(DateTimeOffset at) => at.ToOffset(TimeSpan.FromHours(7)).ToString("HH:mm 'ngày' dd/MM/yyyy", CultureInfo.InvariantCulture);

    private static Guid DerivedId(string key)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(key));
        hash[6] = (byte)((hash[6] & 0x0F) | 0x50);
        hash[8] = (byte)((hash[8] & 0x3F) | 0x80);
        return new Guid(hash.AsSpan(0, 16));
    }

    private static string Clip(string value, int max) => value.Length <= max ? value : value[..(max - 1)] + "…";
}
