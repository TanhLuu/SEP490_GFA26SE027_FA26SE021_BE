using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Domain.Entities;
using BizConnect.B2BNetworking.Domain.Rules;
using BizConnect.B2BNetworking.Domain.Enums;
using BizConnect.B2BNetworking.Application.Features.Networking;

namespace BizConnect.B2BNetworking.Application.Features.Matching;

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
        return preferred;
    }
    public static void Need(BusinessNeed need, Guid tenant, bool eligibleOwner, DateTimeOffset now)
    {
        if (tenant == Guid.Empty) throw new RequestFailure(400, "MATCHING_TENANT_REQUIRED");
        // Partners are matched on the post's own delivery window too, as they are (MatchingContextStore).
        if (need.Status != BusinessNeedStatus.ACTIVE || need.ExpiresAt is null || need.ExpiresAt <= now
            || need.RequiredUntil is { } until && until <= now)
            throw new RequestFailure(409, "MATCHING_NEED_NOT_EFFECTIVE");
        if (!eligibleOwner || !need.Scopes.Any(x => x.TenantId == tenant))
            throw new RequestFailure(403, "MATCHING_NEED_TENANT_SCOPE_REQUIRED");
    }
}
public sealed class MatchingContextBuilder(IMatchingContextStore repository, ICurrentActor actor,
    MatchingLimits limits, IClock clock)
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
        var subject = MatchingEvidence.Subject(need);
        var excluded = await repository.ExcludedForNeedAsync(need.CompanyId, need.BusinessNeedId, ct);
        var members = await repository.TenantCandidatesAsync(tenant, limits, restrictTo, ct);
        excluded = MatchingPolicy.PreferredExclusions(need.NeedType.ToString(), members, excluded);
        var units = await repository.UnitsAsync(ct);
        return new(tenant, subject, k, members.Where(x => !excluded.Contains(x.CompanyId)).ToArray(),
            members.Where(x => excluded.Contains(x.CompanyId)).ToArray(),
            restrictTo is null ? MatchingText.CandidateSetVersion(members, excluded) : null, need.CompanyId, units);
    }
}
