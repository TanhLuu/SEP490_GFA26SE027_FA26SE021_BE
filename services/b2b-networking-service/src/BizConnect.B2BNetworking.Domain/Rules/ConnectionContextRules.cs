using BizConnect.B2BNetworking.Domain.Entities;

namespace BizConnect.B2BNetworking.Domain.Rules;

public static class ConnectionContextRules
{
    public static ConnectionContext Create(Guid connection, Guid tenant, string source, Guid? reference, DateTimeOffset now)
    {
        var type = NetworkingPolicy.Context(tenant, source, reference);
        if (connection == Guid.Empty) throw new NetworkingRuleViolation("INVALID_CONNECTION_CONTEXT");
        return new()
        {
            ConnectionContextId = Guid.NewGuid(),
            ConnectionId = connection,
            TenantId = tenant,
            SourceType = type,
            SourceRefId = reference,
            CreatedAt = now.ToUniversalTime()
        };
    }
}
