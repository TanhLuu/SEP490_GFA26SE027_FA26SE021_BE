using System.Text.Json;

namespace BizConnect.CommunityEvent.Application.IntegrationEvents;
public static class IntegrationPayload
{
    // Callers construct explicit versioned event documents; ORM entities/object graphs are not accepted.
    private static readonly JsonSerializerOptions Options = new()
    {
        Converters =
        {
            new System.Text.Json.Serialization.JsonStringEnumConverter(allowIntegerValues: false)
        },
        WriteIndented = false
    };
    public static string Serialize(JsonElement payload)
    {
        if (payload.ValueKind != JsonValueKind.Object)
            throw new ArgumentException("An integration payload must be a JSON object.");
        return JsonSerializer.Serialize(payload, Options);
    }
}
