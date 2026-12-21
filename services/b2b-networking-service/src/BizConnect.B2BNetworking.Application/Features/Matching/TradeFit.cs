namespace BizConnect.B2BNetworking.Application.Features.Matching;

/// <summary>
/// Rank by price and time feasibility, then by relevance adjusted for the remaining trade terms.
/// The displayed relevance is unchanged. Use the same order for new and saved recommendations.
/// Computed when a list is read or validated, from the conditions already evaluated; nothing is stored.
/// </summary>
public static class TradeFit
{
    public const double MinFactor = 0.8;

    /// <summary>A term nobody could compare counts as a neutral 0.75: missing data is not "not met".</summary>
    public const double UnknownValue = 0.75;

    private static readonly Dictionary<string, double> Weights = new(StringComparer.Ordinal)
    {
        ["QUANTITY"] = 0.3, ["PRICE"] = 0.25, ["TIME"] = 0.2, ["MIN_ORDER"] = 0.1, [Specifications.Code] = 0.1, ["LOCATION"] = 0.05,
    };

    /// <summary>
    /// A service (Dịch vụ doanh nghiệp) is not bought by stock on hand: its quantity is a contract length or a
    /// head count, so quantity and minimum order do not rank it.
    /// </summary>
    public static bool IsService(MatchingSubject subject) => subject.ParentCategoryCode == "BUSINESS_SERVICE";

    /// <summary>
    /// 0..1 share of the weighted terms met: MET 1, UNKNOWN <see cref="UnknownValue"/>, NOT_MET 0 except a partial
    /// quantity, which counts by the share covered. Neutral when no term applies.
    /// </summary>
    public static double Fit(IReadOnlyList<TradeCondition>? conditions, bool service)
    {
        double sum = 0, total = 0;
        foreach (var condition in conditions ?? [])
        {
            if (!Weights.TryGetValue(condition.Code, out var weight) || service && condition.Code is "QUANTITY" or "MIN_ORDER") continue;
            total += weight;
            sum += weight * condition.Status switch
            {
                TradeConditions.Met => 1,
                TradeConditions.NotMet => Math.Clamp(condition.Share ?? 0, 0, 1),
                _ => UnknownValue,
            };
        }
        return total == 0 ? UnknownValue : sum / total;
    }

    public static double Factor(IReadOnlyList<TradeCondition>? conditions, bool service) =>
        MinFactor + (1 - MinFactor) * Fit(conditions, service);

    /// <summary>
    /// Prefer offers meeting stated price and time constraints, then unknowns, then confirmed conflicts.
    /// Within each group rank by adjusted relevance. Equal values keep the incoming order (the AI's
    /// ranking, or relevance then company id).
    /// </summary>
    internal static (int Tier, double Value) RankingKey(double relevance, IReadOnlyList<TradeCondition>? terms, bool service)
    {
        var known = false;
        var unknown = false;
        foreach (var term in terms ?? [])
        {
            if (term.Code is not ("PRICE" or "TIME")) continue;
            if (term.Status == TradeConditions.NotMet) return (-1, relevance * Factor(terms, service));
            known = true;
            unknown |= term.Status != TradeConditions.Met;
        }
        return (known && !unknown ? 1 : 0, relevance * Factor(terms, service));
    }

    public static T[] Order<T>(IEnumerable<T> items, Func<T, double> relevance, Func<T, IReadOnlyList<TradeCondition>?> conditions,
        bool service) =>
        items.OrderByDescending(item => RankingKey(relevance(item), conditions(item), service)).ToArray();
}
