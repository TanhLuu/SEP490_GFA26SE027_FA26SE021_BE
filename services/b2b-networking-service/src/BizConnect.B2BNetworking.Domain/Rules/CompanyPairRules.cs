using BizConnect.B2BNetworking.Domain.Entities;

namespace BizConnect.B2BNetworking.Domain.Rules;

public static class CompanyPairRules
{
    // Ordinal UUID text order is independent of direction and culture.
    public static CompanyPair Create(Guid from, Guid to)
    {
        if (from == Guid.Empty || to == Guid.Empty || from == to) throw new NetworkingRuleViolation("INVALID_CONNECTION_PAIR");
        return string.CompareOrdinal(from.ToString("N"), to.ToString("N")) < 0 ? new(from, to) : new(to, from);
    }

    public static bool Contains(this CompanyPair pair, Guid company) => company == pair.CompanyAId || company == pair.CompanyBId;
}
