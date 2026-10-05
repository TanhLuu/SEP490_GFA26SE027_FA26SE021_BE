using System.Text.Json;
using System.Text.Json.Nodes;
using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Domain.Entities;

namespace BizConnect.IAM.Infrastructure.Integration;

/// <summary>Stores tracing and delivery scheduling in reserved JSON metadata without a schema migration.</summary>
internal static class EventMetadata
{
    internal static void Stamp(OutboxMessage row, IntegrationContext context)
    {
        var json = JsonNode.Parse(row.Payload.RootElement.GetRawText())!.AsObject();
        json["_integration"] = JsonSerializer.SerializeToNode(new { correlationId = context.CorrelationId, causationId = context.CausationId });
        row.Payload = JsonSerializer.SerializeToDocument(json);
    }

    internal static void RetryAt(OutboxMessage row, DateTimeOffset next)
    {
        var json = JsonNode.Parse(row.Payload.RootElement.GetRawText())!.AsObject();
        json["_dispatch"] = JsonSerializer.SerializeToNode(new { notBefore = next.ToUnixTimeMilliseconds() });
        row.Payload = JsonSerializer.SerializeToDocument(json);
    }

    internal static IntegrationEnvelope Envelope(OutboxMessage row)
    {
        var json = JsonNode.Parse(row.Payload.RootElement.GetRawText())!.AsObject();
        var correlation = json["_integration"]?["correlationId"]?.GetValue<string>();
        var cause = json["_integration"]?["causationId"]?.GetValue<Guid>();
        json.Remove("_integration"); json.Remove("_dispatch");
        // Historical rows predate metadata. EventId provides a stable fallback across retries.
        return new(row.EventId, row.EventType, row.PayloadVersion, "iam-service", row.AggregateType, row.AggregateId,
            row.OccurredAt, IntegrationContext.IsSafe(correlation) ? correlation! : row.EventId.ToString("N"), cause,
            JsonSerializer.SerializeToElement(json));
    }
}
