using BizConnect.CommunityEvent.Domain.Enums;

namespace BizConnect.CommunityEvent.Domain.Integration;
public sealed class InboxMessage
{
    public Guid EventId { get; set; }
    public string EventType { get; set; } = null!;
    public string ProducerService { get; set; } = null!;
    public string? AggregateType { get; set; }
    public Guid? AggregateId { get; set; }
    public int PayloadVersion { get; set; }
    public string Payload { get; set; } = null!;
    public DateTimeOffset OccurredAt { get; set; }
    public DateTimeOffset ReceivedAt { get; set; }
    public DateTimeOffset? ProcessedAt { get; set; }
    public InboxStatus Status { get; set; } = InboxStatus.PENDING;
    public int RetryCount { get; set; }
    public string? LastError { get; set; }
}
