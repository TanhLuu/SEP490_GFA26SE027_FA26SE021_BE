
namespace BizConnect.B2BNetworking.Domain.Entities;

public sealed class MeetingHistory
{
    public Guid MeetingHistoryId { get; set; }
    public Guid MeetingId { get; set; }
    public string EventType { get; set; } = "";
    public string? Details { get; set; }
    public Guid? ChangedByAccountId { get; set; }
    public DateTimeOffset OccurredAt { get; set; }
}
