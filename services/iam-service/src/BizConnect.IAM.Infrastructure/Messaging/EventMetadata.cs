using System.Text.Json;
using System.Text.Json.Nodes;
using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Domain.Entities;

namespace BizConnect.IAM.Infrastructure.Messaging;

/// <summary>Stores tracing in reserved JSON metadata without a schema migration.</summary>
internal static class EventMetadata
{
    internal static void Stamp(OutboxMessage row, IntegrationContext context)
    {
        var json = JsonNode.Parse(row.Payload.RootElement.GetRawText())!.AsObject();
        json["_integration"] = JsonSerializer.SerializeToNode(new { correlationId = context.CorrelationId, causationId = context.CausationId });
        row.Payload = JsonSerializer.SerializeToDocument(json);
    }
}
