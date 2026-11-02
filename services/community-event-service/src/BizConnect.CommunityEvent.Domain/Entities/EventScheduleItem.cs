namespace BizConnect.CommunityEvent.Domain.Events;
public sealed class EventScheduleItem
{
    public Guid ScheduleItemId { get; set; }
    public Guid EventId { get; set; }
    public string Title { get; set; } = null!;
    public string? Description { get; set; }
    public DateTimeOffset StartsAt { get; set; }
    public DateTimeOffset EndsAt { get; set; }
    public int SortOrder { get; set; }
}
