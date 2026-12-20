using System.Text.Json;

namespace BizConnect.IAM.Domain.Entities;

/// <summary>Account event kept as IAM's own record (it is not sent to other services): the SA account status history
/// and the association audit evidence read it.</summary>
public sealed class OutboxMessage
{
    public Guid EventId { get; set; }
    public required string EventType { get; set; }
    public string? AggregateType { get; set; }
    public Guid? AggregateId { get; set; }
    public int PayloadVersion { get; set; }
    public required JsonDocument Payload { get; set; }
    public DateTimeOffset OccurredAt { get; set; }
    /// <summary>The association the event belongs to; IAM persistence sets it from the payload when the event is saved.</summary>
    public Guid? TenantId { get; set; }
}
