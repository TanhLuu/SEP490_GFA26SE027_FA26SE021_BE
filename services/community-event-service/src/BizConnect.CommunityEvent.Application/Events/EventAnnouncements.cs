using System.Text.Json;
using BizConnect.CommunityEvent.Application.Integration;
using BizConnect.CommunityEvent.Domain.Events;
using BizConnect.CommunityEvent.Domain.Integration;

namespace BizConnect.CommunityEvent.Application.Events;

/// <summary>"An event was published" fact; delivered to member Business Owners as an in-app notification.</summary>
public static class EventAnnouncements
{
    public const string Published = "community.event.published.v1";

    public static OutboxMessage PublishedMessage(Event e, DateTimeOffset at)
    {
        var payload = IntegrationPayload.Serialize(JsonSerializer.SerializeToElement(new
        {
            e.EventId, e.TenantId, e.Title, e.StartsAt, e.VenueName, PayloadVersion = 1
        }));
        return OutboxMessage.CreatePending(new(Guid.NewGuid(), Published, 1, payload, at, "Event", e.EventId));
    }

    public sealed record PublishedFact(Guid EventId, Guid TenantId, string Title, DateTimeOffset StartsAt, string? VenueName);
}
