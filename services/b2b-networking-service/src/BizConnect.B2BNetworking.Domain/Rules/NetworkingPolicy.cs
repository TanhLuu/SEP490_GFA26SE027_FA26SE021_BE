using BizConnect.B2BNetworking.Domain.Enums;

namespace BizConnect.B2BNetworking.Domain.Rules;

public static class NetworkingPolicy
{
    public static string? OptionalText(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        if (text.Trim().Length > 4000 || text.Any(c => char.IsControl(c) && c is not ('\n' or '\r' or '\t')))
            throw new NetworkingRuleViolation("INVALID_NETWORKING_TEXT");
        return text.Trim();
    }
    public static ConnectionSourceType Context(Guid tenant, string source, Guid? reference)
    {
        if (tenant == Guid.Empty || !DomainEnum.TryParse<ConnectionSourceType>(source, out var type) ||
            (type == ConnectionSourceType.DIRECT ? reference.HasValue : !reference.HasValue || reference == Guid.Empty))
            throw new NetworkingRuleViolation("INVALID_CONNECTION_CONTEXT");
        return type;
    }
}
