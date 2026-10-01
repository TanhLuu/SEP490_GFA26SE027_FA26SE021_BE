using BizConnect.IAM.Domain.Enums;
using System.Text.Json;

namespace BizConnect.IAM.Domain.Entities;

/// <summary>Durable local event intent. Publisher acceptance and database commit are separate, so the same EventId may be delivered again.</summary>
public sealed class OutboxMessage
{
    public Guid EventId { get; set; }
    public required string EventType { get; set; }
    public string? AggregateType { get; set; }
    public Guid? AggregateId { get; set; }
    public int PayloadVersion { get; set; }
    public required JsonDocument Payload { get; set; }
    public DateTimeOffset OccurredAt { get; set; }
    public DateTimeOffset? PublishedAt { get; set; }
    public OutboxMessageStatus Status { get; set; }
    public int RetryCount { get; set; } = 0;
    public string? LastError { get; set; }
}
