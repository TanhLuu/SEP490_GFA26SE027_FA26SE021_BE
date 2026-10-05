using BizConnect.IAM.Domain.Enums;
using System.Text.Json;

namespace BizConnect.IAM.Domain.Entities;

/// <summary>Authenticated event identity and processing evidence. PROCESSED commits atomically with local business and Outbox effects.</summary>
public sealed class InboxMessage
{
    public Guid EventId { get; set; }
    public required string EventType { get; set; }
    public required string ProducerService { get; set; }
    public string? AggregateType { get; set; }
    public Guid? AggregateId { get; set; }
    public int PayloadVersion { get; set; }
    public required JsonDocument Payload { get; set; }
    public DateTimeOffset OccurredAt { get; set; }
    public DateTimeOffset ReceivedAt { get; set; }
    public DateTimeOffset? ProcessedAt { get; set; }
    public InboxMessageStatus Status { get; set; }
    public int RetryCount { get; set; } = 0;
    public string? LastError { get; set; }
}
