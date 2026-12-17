using BizConnect.CommunityEvent.Domain.Enums;

namespace BizConnect.CommunityEvent.Domain.Events;
public sealed class Event
{
    internal readonly List<EventScheduleItem> _schedule = [];
    public Guid EventId { get; set; }
    public Guid TenantId { get; set; }
    public string Title { get; set; } = null!;
    public string? Description { get; set; }
    public ContentVisibility Visibility { get; set; }
    public EventStatus Status { get; set; } = EventStatus.DRAFT;
    public EventFormat EventFormat { get; set; }
    public string? VenueName { get; set; }
    public string? AddressText { get; set; }
    public string? OnlineUrl { get; set; }
    public int? Capacity { get; set; }
    public DateTimeOffset? RegistrationOpensAt { get; set; }
    public DateTimeOffset? RegistrationClosesAt { get; set; }
    public DateTimeOffset StartsAt { get; set; }
    public DateTimeOffset EndsAt { get; set; }
    public bool PaymentRequired { get; set; }
    public decimal? FeeAmount { get; set; }
    public Guid CreatedByAccountId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public long Version { get; set; }
    /// <summary>Why the association cancelled the event after publishing it; registrants are told.</summary>
    public string? CancellationReason { get; set; }
    /// <summary>When registrants were reminded, one day before the start.</summary>
    public DateTimeOffset? ReminderSentAt { get; set; }
    public IReadOnlyCollection<EventScheduleItem> Schedule => _schedule.AsReadOnly();
}
