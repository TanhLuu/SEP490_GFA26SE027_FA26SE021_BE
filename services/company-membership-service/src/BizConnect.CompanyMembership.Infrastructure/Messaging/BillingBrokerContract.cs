using System.Text.Json;
using System.Text.Json.Serialization;
using RabbitMQ.Client;

using BizConnect.CompanyMembership.Application.Features.MembershipBilling;
using BizConnect.CompanyMembership.Application.IntegrationEvents;
namespace BizConnect.CompanyMembership.Infrastructure.Messaging;
public static class BillingBrokerContract
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        MaxDepth = 24
    };
    private sealed record Envelope(Guid EventId, string EventType, int PayloadVersion, DateTimeOffset OccurredAt, string ProducerService, string? AggregateType, Guid? AggregateId, JsonElement Payload);
    public static BillingInvoiceEvent? Validate(ReadOnlyMemory<byte> body, IReadOnlyBasicProperties properties, string routingKey, string publisherUser)
    {
        if (body.Length is 0 or > 20000 || properties.ContentType != "application/json" || properties.ContentEncoding != "utf-8" || string.IsNullOrWhiteSpace(publisherUser) || properties.UserId != publisherUser)
            return null;
        try
        {
            using var document = JsonDocument.Parse(body, new JsonDocumentOptions { MaxDepth = 24 });
            if (document.RootElement.ValueKind != JsonValueKind.Object || !UniqueNames(document.RootElement) || document.RootElement.EnumerateObject().Count() != 8)
                return null;
            var envelope = JsonSerializer.Deserialize<Envelope>(body.Span, Json);
            if (envelope is null || envelope.EventId == Guid.Empty || envelope.EventType is not (RabbitMqOptions.EventType or BillingInvoiceIssuedHandlerActions.EventType) || envelope.PayloadVersion != 1 || envelope.ProducerService != "billing-payment-service" || envelope.OccurredAt == default || envelope.OccurredAt.Offset != TimeSpan.Zero || envelope.AggregateType != "Invoice" || envelope.AggregateId is null || envelope.AggregateId == Guid.Empty || properties.MessageId != envelope.EventId.ToString("D") || properties.Type != envelope.EventType || routingKey != envelope.EventType || envelope.Payload.ValueKind != JsonValueKind.Object)
                return null;
            if (envelope.EventType == BillingInvoiceIssuedHandlerActions.EventType)
            {
                if (envelope.Payload.EnumerateObject().Count() != 9)
                    return null;
                var issued = envelope.Payload.Deserialize<MembershipInvoiceIssuedV1>(Json);
                if (issued is null || issued.InvoiceId != envelope.AggregateId || issued.TenantId == Guid.Empty || issued.CompanyId == Guid.Empty || issued.MembershipFeeObligationId == Guid.Empty || issued.Status != "ISSUED" || issued.TotalAmount < 0 || issued.IssuedAt.Offset != TimeSpan.Zero || !MembershipBillingRules.SamePersistedInstant(issued.IssuedAt, envelope.OccurredAt))
                    return null;
                return new(envelope.EventId, envelope.EventType, 1, envelope.Payload.GetRawText(), envelope.OccurredAt);
            }

            if (envelope.Payload.EnumerateObject().Count() != 11)
                return null;
            var payload = envelope.Payload.Deserialize<InvoiceStatusChangedV1>(Json);
            if (payload is null || payload.InvoiceId != envelope.AggregateId || payload.InvoiceId == Guid.Empty || payload.SourceId == Guid.Empty || payload.TenantId == Guid.Empty || payload.PayerId == Guid.Empty || payload.PayeeId is null || payload.PayeeId == Guid.Empty || !MembershipBillingRules.SamePersistedInstant(payload.OccurredAt, envelope.OccurredAt) || payload.OccurredAt.Offset != TimeSpan.Zero || !MembershipBillingRules.InvoiceStatus(payload.FromStatus) || !MembershipBillingRules.InvoiceStatus(payload.ToStatus))
                return null;
            return new(envelope.EventId, envelope.EventType, 1, envelope.Payload.GetRawText(), envelope.OccurredAt);
        }
        catch (Exception e)when (e is JsonException or InvalidOperationException or ArgumentException)
        {
            return null;
        }
    }

    // Do not accept ambiguous last-wins JSON security evidence.
    private static bool UniqueNames(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.Object => value.EnumerateObject().Select(x => x.Name).Distinct(StringComparer.Ordinal).Count() == value.EnumerateObject().Count() && value.EnumerateObject().All(x => UniqueNames(x.Value)),
        JsonValueKind.Array => value.EnumerateArray().All(UniqueNames),
        _ => true
    };
}
