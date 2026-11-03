using BizConnect.B2BNetworking.Domain.Enums;

namespace BizConnect.B2BNetworking.Domain.Entities;

public sealed class OutboxMessage
{
    public Guid EventId { get; set; }
    public string EventType { get; set; } = "";
    public string? AggregateType { get; set; }
    public Guid? AggregateId { get; set; }
    public int PayloadVersion { get; set; }
    public string Payload { get; set; } = "{}";
    public DateTimeOffset OccurredAt { get; set; }
    public DateTimeOffset? PublishedAt { get; set; }
    public OutboxStatus Status { get; set; } = OutboxStatus.PENDING;
    public int RetryCount { get; set; }
    public string? LastError { get; set; }
    public Guid? DeliveryClaimId { get; set; }
    public DateTimeOffset? DeliveryLeaseUntil { get; set; }
    public DateTimeOffset? NextDeliveryAttemptAt { get; set; }
}
