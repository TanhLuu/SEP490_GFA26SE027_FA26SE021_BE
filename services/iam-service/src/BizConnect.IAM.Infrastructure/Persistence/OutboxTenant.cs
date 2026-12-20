using System.Text.Json;

namespace BizConnect.IAM.Infrastructure.Persistence;

/// <summary>
/// The association an account event belongs to, read from its payload: the target scope first, then the owner scope,
/// when that scope is TENANT (written as the name or as 1). Global account security and company scope have none.
/// The migration that added outbox_message.tenant_id applies the same rule to rows written before it.
/// </summary>
internal static class OutboxTenant
{
    public static JsonElement? Property(JsonElement payload, string name)
    {
        if (payload.ValueKind != JsonValueKind.Object) return null;
        foreach (var p in payload.EnumerateObject())
            if (string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase)) return p.Value;
        return null;
    }

    public static Guid? Id(JsonElement payload, string name) =>
        Property(payload, name) is { ValueKind: JsonValueKind.String } p && p.TryGetGuid(out var id) && id != Guid.Empty ? id : null;

    public static Guid? Of(JsonElement payload)
    {
        foreach (var prefix in new[] { "Target", "Owner" })
        {
            var type = Property(payload, prefix + "ScopeType");
            if (type is { ValueKind: JsonValueKind.String } text && text.GetString() == "TENANT"
                || type is { ValueKind: JsonValueKind.Number } number && number.TryGetInt32(out var value) && value == 1)
                return Id(payload, prefix + "ScopeId");
        }
        return null;
    }
}
