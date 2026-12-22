using BizConnect.CommunityEvent.Domain.Rules;
using System.Text.Json;
using BizConnect.CommunityEvent.Domain.Events;
using BizConnect.CommunityEvent.Domain.Integration;

namespace BizConnect.CommunityEvent.Application.IntegrationEvents;
/// <summary>News of an event for the association's members: it was published, and its registration opened at the
/// scheduled time. Each fact is split once into batches with a fixed recipient list; a retry repeats its own batch only.</summary>
public static class EventAnnouncements
{
    public const string Published = "community.event.published.v1";
    public const string RegistrationOpened = "community.event.registration-opened.v1";
    /// <summary>Marks a message that can never be delivered, so it is not retried.</summary>
    public const string Invalid = "INVALID_EVENT_ANNOUNCEMENT";
    public static OutboxMessage PublishedMessage(Event e, DateTimeOffset at) => Message(Guid.NewGuid(), Published, FactOf(e), at);

    /// <summary>Registration of a published event opened later than its publication.</summary>
    public static OutboxMessage RegistrationOpenedMessage(Event e, DateTimeOffset at) => Message(Guid.NewGuid(), RegistrationOpened, FactOf(e), at);

    public static OutboxMessage BatchMessage(Guid id, string kind, PublishedFact fact, Guid[] recipients, DateTimeOffset at) =>
        Message(id, kind, fact with { Recipients = recipients }, at);

    public static string Payload(PublishedFact fact) => IntegrationPayload.Serialize(JsonSerializer.SerializeToElement(fact));

    private static PublishedFact FactOf(Event e) => new(e.EventId, e.TenantId, e.Title, e.StartsAt, e.VenueName, e.RegistrationOpensAt);

    private static OutboxMessage Message(Guid id, string kind, PublishedFact fact, DateTimeOffset at) =>
        OutboxMessageRules.CreatePending(new(id, kind, 1, Payload(fact), at, "Event", fact.EventId));

    /// <param name="RegistrationOpensAt">The opening time when the event was published; null when registration opened at once.</param>
    /// <param name="Recipients">The accounts of this batch; null until the fact is split.</param>
    /// <param name="ToldOpen">The batch was told that registration is open, so it needs no opening notice.</param>
    public sealed record PublishedFact(Guid EventId, Guid TenantId, string Title, DateTimeOffset StartsAt, string? VenueName,
        DateTimeOffset? RegistrationOpensAt = null, Guid[]? Recipients = null, bool ToldOpen = false);
}
