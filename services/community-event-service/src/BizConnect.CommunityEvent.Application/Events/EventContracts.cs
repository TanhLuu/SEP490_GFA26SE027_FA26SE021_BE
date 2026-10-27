using BizConnect.CommunityEvent.Domain;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Domain.Events;
using BizConnect.CommunityEvent.Domain.Integration;

namespace BizConnect.CommunityEvent.Application.Events;

public sealed record EventUpdateRequest(long Version, EventConfiguration Configuration);
public sealed record EventVersionRequest(long Version);
public sealed record EventScheduleDto(Guid ScheduleItemId, string Title, string? Description, DateTimeOffset StartsAt, DateTimeOffset EndsAt, int SortOrder);
public sealed record EventDto(Guid EventId, Guid TenantId, string Title, string? Description, ContentVisibility Visibility, EventStatus Status,
    string? VenueName, string? AddressText, string? OnlineUrl, int? Capacity, DateTimeOffset? RegistrationOpensAt,
    DateTimeOffset? RegistrationClosesAt, DateTimeOffset StartsAt, DateTimeOffset EndsAt, bool PaymentRequired,
    Guid CreatedByAccountId, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt, long Version, IReadOnlyList<EventScheduleDto> Schedule)
{
    public static EventDto From(Event e) => new(e.EventId, e.TenantId, e.Title, e.Description, e.Visibility, e.Status,
        e.VenueName, e.AddressText, e.OnlineUrl, e.Capacity, e.RegistrationOpensAt, e.RegistrationClosesAt, e.StartsAt,
        e.EndsAt, e.PaymentRequired, e.CreatedByAccountId, e.CreatedAt, e.UpdatedAt, e.Version,
        e.Schedule.OrderBy(i => i.SortOrder).ThenBy(i => i.StartsAt).ThenBy(i => i.ScheduleItemId)
            .Select(i => new EventScheduleDto(i.ScheduleItemId, i.Title, i.Description, i.StartsAt, i.EndsAt, i.SortOrder)).ToArray());
}
public sealed record EventSummary(Guid EventId, string Title, ContentVisibility Visibility, EventStatus Status, DateTimeOffset StartsAt, DateTimeOffset EndsAt, bool PaymentRequired, string? VenueName = null, string? AddressText = null, EventRegistrationStatus? RegistrationStatus = null, int? Capacity = null, int RegisteredCount = 0);
public sealed record EventRegistrationDto(Guid RegistrationId, Guid EventId, Guid AccountId, Guid CompanyId, Guid? MembershipId,
    EventRegistrationStatus Status, DateTimeOffset RegisteredAt, DateTimeOffset? CancelledAt, Guid? BillingInvoiceId, long Version, DateTimeOffset? HoldExpiresAt = null, string? CompanyName = null, string? AccountName = null)
{
    public static EventRegistrationDto From(EventRegistration r) => new(r.RegistrationId, r.EventId, r.AccountId, r.CompanyId,
        r.MembershipId, r.Status, r.RegisteredAt, r.CancelledAt, r.BillingInvoiceId, r.Version, r.HoldExpiresAt);
}
public interface IEventRepository
{
    Task<Event> CreateDraftAsync(Guid tenant, Func<DateTimeOffset, Event> create, CancellationToken ct);
    Task<EventQuotaUsage> QuotaUsageAsync(Guid tenant, CancellationToken ct);

    void MarkEventChanged(Event e);
    Task<Event?> FindAsync(Guid tenant, Guid id, CancellationToken ct);
    Task<T> WithLockedAsync<T>(Guid tenant, Guid id, Func<Event, Task<T>> action, CancellationToken ct);
    Task<PageResult<EventSummary>> ListAsync(Guid tenant, PageRequest page, EventParticipantContext? participant, CancellationToken ct, string? view = null, string? status = null);
    Task<EventRegistration?> RegistrationAsync(Guid eventId, Guid account, CancellationToken ct);
    Task<EventRegistration?> RegistrationByIdAsync(Guid eventId, Guid registration, CancellationToken ct);
    Task<IReadOnlyList<EventRegistration>> LifecycleRegistrationsAsync(Guid eventId, CancellationToken ct);
    Task<long> OccupiedAsync(Guid eventId, CancellationToken ct);
    void AddRegistration(EventRegistration registration);
    Task<PageResult<EventRegistrationDto>> RegistrationsAsync(Guid eventId, PageRequest page, string? status, CancellationToken ct);
    Task<InboxMessage?> FindInboxAsync(Guid messageId, CancellationToken ct);
    void AddInbox(InboxMessage message);
}
