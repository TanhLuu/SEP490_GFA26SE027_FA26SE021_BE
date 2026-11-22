using BizConnect.B2BNetworking.Domain.Entities;
using BizConnect.B2BNetworking.Domain.Enums;

namespace BizConnect.B2BNetworking.Domain.Rules;

public static class ConnectionHistoryRules
{
    public static ConnectionHistory Create(Guid connection, ConnectionStatus? from, ConnectionStatus to, Guid account, string? reason, DateTimeOffset now)
    {
        if (connection == Guid.Empty || account == Guid.Empty || !Enum.IsDefined(to) || from is { } f && !Enum.IsDefined(f))
            throw new NetworkingRuleViolation("INVALID_CONNECTION_HISTORY");
        return new()
        {
            ConnectionHistoryId = Guid.NewGuid(),
            ConnectionId = connection,
            FromStatus = from,
            ToStatus = to,
            ChangedByAccountId = account,
            Reason = NetworkingPolicy.OptionalText(reason),
            OccurredAt = now.ToUniversalTime()
        };
    }
}
