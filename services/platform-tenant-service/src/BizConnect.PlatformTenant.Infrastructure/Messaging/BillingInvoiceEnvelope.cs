

using System.Text.Json;

using System.Text.Json.Serialization;

namespace BizConnect.PlatformTenant.Infrastructure.Messaging;
public sealed record BillingInvoiceEnvelope(Guid EventId, string EventType, int PayloadVersion, DateTimeOffset OccurredAt, string ProducerService, string? AggregateType, Guid? AggregateId, JsonElement Payload)
{
    public const string Type = "billing.invoice.status_changed.v1";
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        MaxDepth = 24
    };
    public bool Valid() => EventId != Guid.Empty && EventType == Type && PayloadVersion == 1 && ProducerService == "billing-payment-service" && AggregateType == "Invoice" && AggregateId is { } id && id != Guid.Empty && OccurredAt != default && OccurredAt.Offset == TimeSpan.Zero && OccurredAt <= DateTimeOffset.UtcNow.AddSeconds(30) && Payload.ValueKind == JsonValueKind.Object;
}
