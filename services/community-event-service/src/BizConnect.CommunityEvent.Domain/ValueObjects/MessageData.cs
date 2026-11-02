using System.Text.Json;

namespace BizConnect.CommunityEvent.Domain.ValueObjects;
public sealed record MessageData(Guid EventId, string EventType, int PayloadVersion, string Payload, DateTimeOffset OccurredAt, string? AggregateType = null, Guid? AggregateId = null)
{
    public void Validate()
    {
        if (EventId == Guid.Empty || PayloadVersion < 1 || AggregateId == Guid.Empty)
            throw new ArgumentException("Event identifiers and payload version must be valid.");
        Text(EventType, 150);
        if (AggregateType is not null)
            Text(AggregateType, 100);
        using var document = JsonDocument.Parse(Payload);
        if (document.RootElement.ValueKind != JsonValueKind.Object)
            throw new ArgumentException("Integration payload must be a JSON object.");
    }

    internal static void Text(string value, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length > maxLength)
            throw new ArgumentException($"Value must contain between 1 and {maxLength} characters.");
    }
}
