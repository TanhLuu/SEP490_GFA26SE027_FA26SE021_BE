using BizConnect.B2BNetworking.Application.Common;
using System.Text.Json;
using MediatR;

namespace BizConnect.B2BNetworking.Application.Features.Projections;

public sealed record IndustryInput(Guid IndustryId, string IndustryName);

public static class ProjectionValidation
{
    public static void Require(bool condition)
    {
        if (!condition) throw new RequestFailure(400, "INVALID_PROJECTION_EVENT");
    }

    public static void Text(string? value, int max) =>
        Require(!string.IsNullOrWhiteSpace(value) && value.Length <= max);

    public static void Version(long version, DateTimeOffset updatedAt) =>
        Require(version >= 0 && updatedAt != default && updatedAt.Offset == TimeSpan.Zero);

    public static void Envelope(IntegrationEnvelope envelope)
    {
        Require(envelope.EventId != Guid.Empty && envelope.PayloadVersion > 0 &&
            envelope.OccurredAt != default && envelope.OccurredAt.Offset == TimeSpan.Zero &&
            envelope.AggregateId != Guid.Empty && (envelope.AggregateType is null || envelope.AggregateType.Length <= 100));
        Text(envelope.EventType, 150);
        Text(envelope.ProducerService, 100);
        Require(envelope.Payload.Length <= 1_048_576);
        try { using var document = JsonDocument.Parse(envelope.Payload); }
        catch (JsonException) { throw new RequestFailure(400, "INVALID_PROJECTION_EVENT"); }
    }
}
