using System.Text.Json;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Rules;

namespace BizConnect.PlatformTenant.Application.Features.IntegrationEvents;
public static class AssociationAdminAccessRequest
{
    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web);
    public static OutboxMessage Create(string eventType, Guid accountId, Guid tenantId, DateTimeOffset occurredAt, long lifecycleVersion = 1)
    {
        var commandId = Guid.NewGuid();
        return OutboxMessageRules.Create(commandId, eventType, "Tenant", tenantId, 1, JsonSerializer.Serialize(new AssociationAdminAccessCommand(commandId, accountId, tenantId, lifecycleVersion), SerializerOptions), occurredAt);
    }
}
