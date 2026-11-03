using BizConnect.B2BNetworking.Domain.Enums;

namespace BizConnect.B2BNetworking.Domain.Entities;

public sealed class Meeting
{
    public Guid MeetingId { get; set; }
    public Guid ConnectionId { get; set; }
    public string Title { get; set; } = "";
    public string? Description { get; set; }
    public MeetingType MeetingType { get; set; }
    public string? LocationText { get; set; }
    public string? MeetingUrl { get; set; }
    public DateTimeOffset StartsAt { get; set; }
    public DateTimeOffset EndsAt { get; set; }
    public MeetingStatus Status { get; set; } = MeetingStatus.PROPOSED;
    public Guid CreatedByAccountId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public long Version { get; set; }
}
