using BizConnect.B2BNetworking.Domain;
using BizConnect.B2BNetworking.Application.Networking;
namespace BizConnect.B2BNetworking.Application.Matching;

public static class MatchingPolicy
{
    public static IReadOnlySet<Guid> PreferredExclusions(string direction, IReadOnlyList<MatchingCompany> companies, IReadOnlySet<Guid> excluded)
    {
        var preferred = PreferredCandidates(direction, companies.Where(x => !excluded.Contains(x.CompanyId)).ToArray());
        return excluded.Concat(companies.Where(x => !preferred.Contains(x.CompanyId)).Select(x => x.CompanyId)).ToHashSet();
    }
    public static IReadOnlySet<Guid> PreferredCandidates(string direction, IReadOnlyList<MatchingCompany> companies)
    {
        var complement = direction == "BUY" ? "SELL" : "BUY";
        var preferred = companies.Where(x => x.Posts?.Any(p => p.Direction == complement) == true).Select(x => x.CompanyId).ToHashSet();
        return preferred.Count > 0 ? preferred : companies.Select(x => x.CompanyId).ToHashSet();
    }
    public static void Need(BusinessNeed need, Guid tenant, bool eligibleOwner, DateTimeOffset now)
    {
        if (tenant == Guid.Empty) throw new RequestFailure(400, "MATCHING_TENANT_REQUIRED");
        if (!NeedEffective(need.Status, need.ValidFrom, need.ValidUntil, now))
            throw new RequestFailure(409, "MATCHING_NEED_NOT_EFFECTIVE");
        if (!eligibleOwner || !need.Scopes.Any(x => x.TenantId == tenant))
            throw new RequestFailure(403, "MATCHING_NEED_TENANT_SCOPE_REQUIRED");
    }
    public static bool NeedEffective(string status, DateTimeOffset? from, DateTimeOffset? until, DateTimeOffset now) =>
        status == "ACTIVE" && BusinessNeedPolicy.IsEffective(from, until, now);
}
public sealed class MatchingContextBuilder(IMatchingContextRepository repository, ICurrentActor actor,
    IClock clock, MatchingLimits limits)
{
    /// <summary>Owner request: the authenticated Company must own the need.</summary>
    public async Task<MatchingContext> NeedAsync(Guid company, Guid id, Guid tenant, int? topK,
        IReadOnlyCollection<Guid>? restrictTo, CancellationToken ct)
    {
        NetworkingExecution.Owner(actor, company);
        var k = limits.TopK(topK);
        if (tenant == Guid.Empty) throw new RequestFailure(400, "MATCHING_TENANT_REQUIRED");
        var need = await repository.NeedAsync(company, id, ct) ?? throw new RequestFailure(404, "MATCHING_NEED_NOT_FOUND");
        return await NeedContextAsync(need, tenant, k, restrictTo, ct);
    }
    /// <summary>Background refresh: no actor; the same eligibility rules apply.</summary>
    public async Task<MatchingContext> SystemNeedAsync(Guid id, Guid tenant, IReadOnlyCollection<Guid>? restrictTo, CancellationToken ct)
    {
        var need = await repository.NeedByIdAsync(id, ct) ?? throw new RequestFailure(404, "MATCHING_NEED_NOT_FOUND");
        return await NeedContextAsync(need, tenant, limits.MaxTopK, restrictTo, ct);
    }
    /// <summary>Checks that recommendations for the need may be shown to its owner now (no candidate loading).</summary>
    public async Task<BusinessNeed> ReadableNeedAsync(Guid company, Guid id, Guid tenant, CancellationToken ct)
    {
        NetworkingExecution.Owner(actor, company);
        if (tenant == Guid.Empty) throw new RequestFailure(400, "MATCHING_TENANT_REQUIRED");
        var need = await repository.NeedAsync(company, id, ct) ?? throw new RequestFailure(404, "MATCHING_NEED_NOT_FOUND");
        MatchingPolicy.Need(need, tenant, await repository.EligibleAsync(tenant, need.CompanyId, ct), clock.UtcNow);
        return need;
    }
    private async Task<MatchingContext> NeedContextAsync(BusinessNeed need, Guid tenant, int k,
        IReadOnlyCollection<Guid>? restrictTo, CancellationToken ct)
    {
        MatchingPolicy.Need(need, tenant, await repository.EligibleAsync(tenant, need.CompanyId, ct), clock.UtcNow);
        var subject = new MatchingSubject("NEED", need.BusinessNeedId, limits.Text(need.Title), limits.Text(need.Description),
            need.NeedType, need.ValidUntil, need.Version);
        var excluded = await repository.ExcludedForNeedAsync(need.CompanyId, need.BusinessNeedId, ct);
        var members = await repository.TenantCandidatesAsync(tenant, limits, restrictTo, ct);
        excluded = MatchingPolicy.PreferredExclusions(need.NeedType, members, excluded);
        return new(tenant, subject, k, members.Where(x => !excluded.Contains(x.CompanyId)).ToArray(),
            members.Where(x => excluded.Contains(x.CompanyId)).ToArray(),
            restrictTo is null ? MatchingText.CandidateSetVersion(members, excluded) : null, need.CompanyId);
    }
}
