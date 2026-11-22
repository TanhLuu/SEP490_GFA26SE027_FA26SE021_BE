using BizConnect.InsightsAudit.Domain.Enums;

namespace BizConnect.InsightsAudit.Domain.Entities;

public sealed class InboxMessage
{
    public Guid EventId { get; set; }
    public string EventType { get; set; } = "";
    public string ProducerService { get; set; } = "";
    public string? AggregateType { get; set; }
    public Guid? AggregateId { get; set; }
    public int PayloadVersion { get; set; }
    public string Payload { get; set; } = "";
    public DateTimeOffset OccurredAt { get; set; }
    public DateTimeOffset ReceivedAt { get; set; }
    public DateTimeOffset? ProcessedAt { get; set; }
    public InboxStatus Status { get; set; }
}
