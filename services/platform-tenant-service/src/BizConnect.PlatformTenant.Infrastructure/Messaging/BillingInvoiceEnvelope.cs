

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
    /// <summary>Receiving-account review notices travel on the same authenticated Billing binding.</summary>
    public const string PayoutType = BizConnect.PlatformTenant.Application.Features.SupportNotifications.PayoutAccountNotice.BillingEventType;
    public static bool Known(string type) => type is Type or PayoutType;
    public bool Valid() => EventId != Guid.Empty && (EventType == Type && AggregateType == "Invoice" || EventType == PayoutType && AggregateType == "PayoutAccount") && PayloadVersion == 1 && ProducerService == "billing-payment-service" && AggregateId is { } id && id != Guid.Empty && OccurredAt != default && OccurredAt.Offset == TimeSpan.Zero && OccurredAt <= DateTimeOffset.UtcNow.AddSeconds(30) && Payload.ValueKind == JsonValueKind.Object;
}
