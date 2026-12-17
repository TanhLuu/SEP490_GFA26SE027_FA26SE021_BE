using BizConnect.B2BNetworking.Domain.Entities;
using BizConnect.B2BNetworking.Domain.Enums;

namespace BizConnect.B2BNetworking.Domain.Rules;

public static class ConnectionRules
{
    public static CompanyPair Pair(this Connection connection) => new(connection.CompanyAId, connection.CompanyBId);
    public static Connection Request(Guid requester, Guid target, DateTimeOffset now)
    {
        var pair = CompanyPairRules.Create(requester, target);
        return new()
        {
            ConnectionId = Guid.NewGuid(),
            CompanyAId = pair.CompanyAId,
            CompanyBId = pair.CompanyBId,
            RequestedByCompanyId = requester,
            RequestedAt = now.ToUniversalTime()
        };
    }
    public static void Transition(this Connection connection, Guid company, string next, long expectedVersion, DateTimeOffset now) =>
        connection.Transition(company, DomainEnum.TryParse<ConnectionStatus>(next, out var status) ? status
            : throw new NetworkingRuleViolation("INVALID_CONNECTION_TRANSITION"), expectedVersion, now);
    public static void Transition(this Connection connection, Guid company, ConnectionStatus next, long expectedVersion, DateTimeOffset now)
    {
        if (!connection.Pair().Contains(company)) throw new NetworkingRuleViolation("CONNECTION_PARTICIPANT_REQUIRED");
        if (expectedVersion < 0 || expectedVersion != connection.Version) throw new NetworkingRuleViolation("CONNECTION_VERSION_CONFLICT", true);
        if (next is ConnectionStatus.CONNECTED or ConnectionStatus.DECLINED)
        {
            if (company == connection.RequestedByCompanyId) throw new NetworkingRuleViolation("CONNECTION_RECIPIENT_REQUIRED");
            if (connection.Status != ConnectionStatus.PENDING) throw new NetworkingRuleViolation("CONNECTION_STATE_CONFLICT", true);
        }
        else if (next == ConnectionStatus.CANCELLED)
        {
            if (connection.Status != ConnectionStatus.PENDING || company != connection.RequestedByCompanyId)
                throw new NetworkingRuleViolation("CONNECTION_REQUESTER_REQUIRED");
        }
        else if (next == ConnectionStatus.CLOSED)
        {
            if (connection.Status != ConnectionStatus.CONNECTED) throw new NetworkingRuleViolation("CONNECTION_STATE_CONFLICT", true);
        }
        else if (next == ConnectionStatus.BLOCKED)
        {
            if (connection.Status is not (ConnectionStatus.PENDING or ConnectionStatus.CONNECTED)) throw new NetworkingRuleViolation("CONNECTION_STATE_CONFLICT", true);
        }
        else throw new NetworkingRuleViolation("INVALID_CONNECTION_TRANSITION");
        connection.Status = next;
        if (next == ConnectionStatus.CONNECTED) connection.ConnectedAt ??= now.ToUniversalTime();
        if (next is ConnectionStatus.CLOSED or ConnectionStatus.CANCELLED or ConnectionStatus.DECLINED or ConnectionStatus.BLOCKED) connection.ClosedAt = now.ToUniversalTime();
        if (next == ConnectionStatus.BLOCKED) connection.BlockedByCompanyId = company;
        connection.Version = checked(connection.Version + 1);
    }
    public static void Unblock(this Connection connection, Guid company, long expectedVersion, DateTimeOffset now)
    {
        if (!connection.Pair().Contains(company)) throw new NetworkingRuleViolation("CONNECTION_PARTICIPANT_REQUIRED");
        if (connection.Status != ConnectionStatus.BLOCKED) throw new NetworkingRuleViolation("CONNECTION_STATE_CONFLICT", true);
        if (connection.BlockedByCompanyId != company) throw new NetworkingRuleViolation("CONNECTION_BLOCKER_REQUIRED");
        if (expectedVersion < 0 || expectedVersion != connection.Version) throw new NetworkingRuleViolation("CONNECTION_VERSION_CONFLICT", true);
        connection.Status = ConnectionStatus.CLOSED;
        connection.BlockedByCompanyId = null;
        connection.ClosedAt = now.ToUniversalTime();
        connection.Version = checked(connection.Version + 1);
    }
    // Only the original sender waits after withdrawal or rejection. Closing is mutual.
    public static DateTimeOffset? RetryAt(this Connection connection, Guid company, TimeSpan cooldown) =>
        connection.Status switch
        {
            ConnectionStatus.CANCELLED or ConnectionStatus.DECLINED when company == connection.RequestedByCompanyId
                => connection.ClosedAt + cooldown,
            ConnectionStatus.CLOSED => connection.ClosedAt + cooldown,
            _ => null
        };

    public static void RequestAgain(this Connection connection, Guid requester, DateTimeOffset now, TimeSpan cooldown)
    {
        if (!connection.Pair().Contains(requester)) throw new NetworkingRuleViolation("CONNECTION_PARTICIPANT_REQUIRED");
        if (connection.Status is not (ConnectionStatus.DECLINED or ConnectionStatus.CLOSED or ConnectionStatus.CANCELLED))
            throw new NetworkingRuleViolation("CONNECTION_REOPEN_POLICY_REQUIRED", true);
        if (connection.ClosedAt is null || now < connection.RetryAt(requester, cooldown))
            throw new NetworkingRuleViolation("CONNECTION_RETRY_COOLDOWN", true);
        connection.RequestedByCompanyId = requester;
        connection.RequestedAt = now.ToUniversalTime();
        connection.ClosedAt = null;
        connection.Status = ConnectionStatus.PENDING;
        connection.Version = checked(connection.Version + 1);
    }
    public static void RequireReusable(this Connection connection)
    {
        if (connection.Status is not (ConnectionStatus.PENDING or ConnectionStatus.CONNECTED)) throw new NetworkingRuleViolation("CONNECTION_REOPEN_POLICY_REQUIRED", true);
    }
}
