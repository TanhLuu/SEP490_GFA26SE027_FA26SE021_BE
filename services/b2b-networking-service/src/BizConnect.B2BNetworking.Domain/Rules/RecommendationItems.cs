using BizConnect.B2BNetworking.Domain.Entities;

namespace BizConnect.B2BNetworking.Domain.Rules;

internal static class RecommendationItems
{
    // In-place diff keeps one tracked instance per key (no delete+insert of the same primary key).
    public static void Replace<TItem>(List<TItem> items, IReadOnlyList<RecommendedCompany> companies, Func<TItem, Guid> key,
        Action<TItem, RecommendedCompany> update, Func<RecommendedCompany, TItem> create)
    {
        if (companies.Select(x => x.CompanyId).Distinct().Count() != companies.Count || companies.Any(x => x.CompanyId == Guid.Empty ||
            !double.IsFinite(x.LexicalScore) || x.LexicalScore < 0))
            throw new ArgumentException("Invalid recommended companies.");
        var desired = companies.ToDictionary(x => x.CompanyId);
        items.RemoveAll(x => !desired.ContainsKey(key(x)));
        foreach (var item in items) update(item, desired[key(item)]);
        foreach (var company in companies.Where(c => !items.Any(x => key(x) == c.CompanyId))) items.Add(create(company));
    }
}
