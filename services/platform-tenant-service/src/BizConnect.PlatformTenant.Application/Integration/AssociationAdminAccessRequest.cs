using System.Text.Json;
using BizConnect.PlatformTenant.Domain.Entities;

namespace BizConnect.PlatformTenant.Application.Integration;

public static class AssociationAdminAccessRequest
{
    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web);

    public static OutboxMessage Create(string eventType, Guid accountId, Guid tenantId, DateTimeOffset occurredAt, long lifecycleVersion = 1)
    {
        var commandId = Guid.NewGuid();
        return OutboxMessage.Create(commandId, eventType, "Tenant", tenantId, 1,
            JsonSerializer.Serialize(new AssociationAdminAccessCommand(commandId, accountId, tenantId, lifecycleVersion), SerializerOptions),
            occurredAt);
    }
}
