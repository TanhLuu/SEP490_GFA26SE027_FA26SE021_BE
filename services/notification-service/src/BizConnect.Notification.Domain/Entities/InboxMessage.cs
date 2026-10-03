using System.Text.Json;
using BizConnect.Notification.Domain.Enums;

namespace BizConnect.Notification.Domain.Entities;

public sealed class InboxMessage
{
    public Guid EventId { get; set; }
    public string EventType { get; set; } = "";
    public string ProducerService { get; set; } = "";
    public string? AggregateType { get; set; }
    public Guid? AggregateId { get; set; }
    public int PayloadVersion { get; set; }
    public JsonDocument Payload { get; set; } = null!;
    public DateTimeOffset OccurredAt { get; set; }
    public DateTimeOffset ReceivedAt { get; set; }
    public DateTimeOffset? ProcessedAt { get; set; }
    public InboxStatus Status { get; set; } = InboxStatus.PENDING;
    public int RetryCount { get; set; }
    public string? LastError { get; set; }
}
