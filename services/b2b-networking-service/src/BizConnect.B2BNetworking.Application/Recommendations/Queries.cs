using BizConnect.B2BNetworking.Application.Matching;
using BizConnect.B2BNetworking.Application.Networking;
using BizConnect.B2BNetworking.Domain;
using MediatR;

namespace BizConnect.B2BNetworking.Application.Recommendations;

// Stored partner recommendations. Reads never call the AI Service; they show the latest stored list
// filtered by the current eligibility of each recommended company.
public sealed record GetNeedRecommendationsQuery(Guid CompanyId, Guid BusinessNeedId, Guid TenantId, int? TopK = null)
    : IRequest<StoredRecommendationsView>;
public sealed record GetNeedRecommendationsOverviewQuery(Guid CompanyId, Guid TenantId, int Page = 1, int PageSize = 10, int PerNeed = 3)
    : IRequest<PagedResult<NeedRecommendationsSummary>>;
public sealed record DismissNeedRecommendationCommand(Guid CompanyId, Guid BusinessNeedId, Guid RecommendedCompanyId) : IRequest<Unit>;
public sealed record RestoreNeedRecommendationCommand(Guid CompanyId, Guid BusinessNeedId, Guid RecommendedCompanyId) : IRequest<Unit>;
public sealed record MarkNeedRecommendationsSeenCommand(Guid CompanyId, Guid BusinessNeedId, Guid TenantId,
    IReadOnlyList<Guid> CompanyIds) : IRequest<Unit>;
public sealed record GetNewRecommendationsCountQuery(Guid CompanyId, Guid TenantId) : IRequest<NewRecommendationsCountView>;

public sealed class RecommendationReader(MatchingContextBuilder builder, IMatchingContextRepository matching,
    IRecommendationRepository store, MatchingLimits limits, ICurrentActor actor, IClock clock)
{
    private const string Method = "DETERMINISTIC_LEXICAL";
    private const string Explanation = "DEFERRED";
    private const int MaxCountedNeeds = 100;

    public async Task<StoredRecommendationsView> NeedAsync(GetNeedRecommendationsQuery q, CancellationToken ct)
    {
        var k = limits.TopK(q.TopK);
        var need = await builder.ReadableNeedAsync(q.CompanyId, q.BusinessNeedId, q.TenantId, ct);
        return await NeedViewAsync(need, q.TenantId, k, ct);
    }

    public async Task<PagedResult<NeedRecommendationsSummary>> OverviewAsync(GetNeedRecommendationsOverviewQuery q, CancellationToken ct)
    {
        NetworkingExecution.Owner(actor, q.CompanyId);
        if (q.TenantId == Guid.Empty) throw new RequestFailure(400, "MATCHING_TENANT_REQUIRED");
        if (q.PerNeed < 1 || q.PerNeed > limits.MaxTopK) throw new RequestFailure(400, "INVALID_MATCHING_TOP_K");
        var pagination = new Pagination(q.Page, q.PageSize); _ = pagination.Offset;
        if (!await matching.EligibleAsync(q.TenantId, q.CompanyId, ct))
            throw new RequestFailure(403, "MATCHING_NEED_TENANT_SCOPE_REQUIRED");
        var needs = await store.OwnScopedNeedsAsync(q.CompanyId, q.TenantId, pagination, ct);
        var items = new List<NeedRecommendationsSummary>();
        foreach (var need in needs.Items)
        {
            // NewCount covers the whole stored list, not only the top PerNeed shown in the overview.
            var full = await NeedViewAsync(need, q.TenantId, limits.MaxTopK, ct);
            items.Add(new(need.BusinessNeedId, need.Title, need.NeedType.ToString(), full.Items.Count(x => x.IsNew),
                full with { Items = full.Items.Take(q.PerNeed).ToArray() }));
        }
        return new(items, needs.Page, needs.PageSize, needs.TotalCount);
    }

    /// <summary>Badge count for the in-app notification: unseen, currently visible partners across the company's needs.</summary>
    public async Task<NewRecommendationsCountView> NewCountAsync(GetNewRecommendationsCountQuery q, CancellationToken ct)
    {
        NetworkingExecution.Owner(actor, q.CompanyId);
        if (q.TenantId == Guid.Empty) throw new RequestFailure(400, "MATCHING_TENANT_REQUIRED");
        if (!await matching.EligibleAsync(q.TenantId, q.CompanyId, ct)) return new(q.TenantId, 0, 0);
        var needs = await store.OwnScopedNeedsAsync(q.CompanyId, q.TenantId, new Pagination(1, MaxCountedNeeds), ct);
        var total = 0; var withNew = 0;
        foreach (var need in needs.Items)
        {
            var count = (await NeedViewAsync(need, q.TenantId, limits.MaxTopK, ct)).Items.Count(x => x.IsNew);
            total += count; if (count > 0) withNew++;
        }
        return new(q.TenantId, total, withNew);
    }

    public async Task<Unit> MarkSeenAsync(MarkNeedRecommendationsSeenCommand q, CancellationToken ct)
    {
        NetworkingExecution.Owner(actor, q.CompanyId);
        if (q.CompanyIds is null || q.CompanyIds.Count < 1 || q.CompanyIds.Count > limits.MaxTopK ||
            q.CompanyIds.Any(x => x == Guid.Empty) || q.CompanyIds.Distinct().Count() != q.CompanyIds.Count)
            throw new RequestFailure(400, "INVALID_SEEN_RECOMMENDATIONS");
        var need = await builder.ReadableNeedAsync(q.CompanyId, q.BusinessNeedId, q.TenantId, ct);
        var visible = await NeedViewAsync(need, q.TenantId, limits.MaxTopK, ct);
        // Ignore partners no longer visible since the client's read. Never clear
        // unseen lower-ranked partners or another tenant's unseen list wholesale.
        var ids = visible.Items.Where(x => q.CompanyIds.Contains(x.CompanyId)).Select(x => x.CompanyId).ToArray();
        await store.MarkSeenAsync(need.BusinessNeedId, ids, clock.UtcNow, ct);
        return Unit.Value;
    }

    public async Task<Unit> SetDismissedAsync(Guid company, Guid needId, Guid recommended, bool dismissed, CancellationToken ct)
    {
        NetworkingExecution.Owner(actor, company);
        if (recommended == Guid.Empty || recommended == company) throw new RequestFailure(400, "INVALID_RECOMMENDED_COMPANY");
        var need = await matching.NeedAsync(company, needId, ct) ?? throw new RequestFailure(404, "MATCHING_NEED_NOT_FOUND");
        await store.SetDismissedAsync(need.BusinessNeedId, recommended, dismissed, clock.UtcNow, ct);
        // Refill the list without the dismissed partner (or with the restored one).
        await store.MarkNeedDirtyAsync(need.BusinessNeedId, clock.UtcNow, ct);
        return Unit.Value;
    }

    private async Task<StoredRecommendationsView> NeedViewAsync(BusinessNeed need, Guid tenant, int k, CancellationToken ct) =>
        await ViewAsync(RecommendationKey.Need, need.BusinessNeedId, tenant, await store.NeedSetAsync(need.BusinessNeedId, tenant, ct),
            await matching.ExcludedForNeedAsync(need.CompanyId, need.BusinessNeedId, ct),
            await store.FeedbackAsync(need.BusinessNeedId, ct), k, ct, need);

    private async Task<StoredRecommendationsView> ViewAsync(string type, Guid subject, Guid tenant, StoredRecommendationSet? set,
        IReadOnlySet<Guid> excluded, IReadOnlyDictionary<Guid, RecommendationFeedbackState>? feedback, int k, CancellationToken ct, BusinessNeed need)
    {
        if (set is null) return new(tenant, type, subject, Method, Explanation, "PENDING", null, true, null, []);
        var ids = set.Items.Select(x => x.CompanyId).Where(x => !excluded.Contains(x)).ToArray();
        // Current eligibility wins over the stored list: members who left, were suspended or hid their profile drop out.
        var current = ids.Length == 0 ? new Dictionary<Guid, MatchingCompany>()
            : (await matching.TenantCandidatesAsync(tenant, limits, ids, ct)).ToDictionary(x => x.CompanyId);
        var subjectChanged = set.SubjectVersion is not null && set.SubjectVersion != need.Version;
        var validPosts = current.Values.ToDictionary(x => x.CompanyId, company => company.Posts ?? []);
        bool HasEvidence(RecommendedCompany x) => !subjectChanged && validPosts.TryGetValue(x.CompanyId, out var posts)
            && MatchingEvidence.ExactPost(x.MatchedPostId, x.MatchedPostVersion, need.NeedType.ToString(), posts) is not null;
        var stale = subjectChanged || set.Items.Any(x => current.ContainsKey(x.CompanyId) && !excluded.Contains(x.CompanyId) && !HasEvidence(x));
        if (stale) await store.MarkDirtyAsync([new(type, subject, tenant)], clock.UtcNow, ct);
        var items = set.Items.Where(x => current.ContainsKey(x.CompanyId) && !excluded.Contains(x.CompanyId) && HasEvidence(x))
            .OrderByDescending(x => x.LexicalScore).ThenBy(x => x.CompanyId.ToString("D"), StringComparer.Ordinal)
            .Take(k).Select((x, index) =>
            {
                var company = current[x.CompanyId];
                var state = feedback is not null && feedback.TryGetValue(x.CompanyId, out var found) ? found : null;
                var related = MatchingEvidence.ExactPost(x.MatchedPostId, x.MatchedPostVersion, need.NeedType.ToString(), company.Posts);
                return new StoredCompanyRecommendationView(company.CompanyId, company.DisplayName, company.Description,
                    company.Industries, index + 1, x.LexicalScore,
                    state?.FirstRecommendedAt, state is not null && state.SeenAt is null, x.ScoreKind, MatchingEvidence.View(related),
                    TradeConditions.Evaluate(need.NeedType.ToString(), need.Trade, need.Unit?.Name, related));
            }).ToArray();
        return new(tenant, type, subject, items.Any(x => x.ScoreKind == "EMBEDDING_COSINE") ? "SEMANTIC_EMBEDDING" : Method, "AVAILABLE", set.GeneratedAt is null || stale && items.Length == 0 ? "PENDING" : "READY", set.GeneratedAt,
            set.DirtySince is not null || stale, set.LastErrorCode, items);
    }
}

public sealed class GetNeedRecommendationsHandler(RecommendationReader reader) : IRequestHandler<GetNeedRecommendationsQuery, StoredRecommendationsView>
{
    public Task<StoredRecommendationsView> Handle(GetNeedRecommendationsQuery request, CancellationToken ct) => reader.NeedAsync(request, ct);
}
public sealed class GetNeedRecommendationsOverviewHandler(RecommendationReader reader)
    : IRequestHandler<GetNeedRecommendationsOverviewQuery, PagedResult<NeedRecommendationsSummary>>
{
    public Task<PagedResult<NeedRecommendationsSummary>> Handle(GetNeedRecommendationsOverviewQuery request, CancellationToken ct) =>
        reader.OverviewAsync(request, ct);
}
public sealed class GetNewRecommendationsCountHandler(RecommendationReader reader)
    : IRequestHandler<GetNewRecommendationsCountQuery, NewRecommendationsCountView>
{
    public Task<NewRecommendationsCountView> Handle(GetNewRecommendationsCountQuery request, CancellationToken ct) => reader.NewCountAsync(request, ct);
}
public sealed class MarkNeedRecommendationsSeenHandler(RecommendationReader reader) : IRequestHandler<MarkNeedRecommendationsSeenCommand, Unit>
{
    public Task<Unit> Handle(MarkNeedRecommendationsSeenCommand request, CancellationToken ct) => reader.MarkSeenAsync(request, ct);
}
public sealed class DismissNeedRecommendationHandler(RecommendationReader reader) : IRequestHandler<DismissNeedRecommendationCommand, Unit>
{
    public Task<Unit> Handle(DismissNeedRecommendationCommand r, CancellationToken ct) =>
        reader.SetDismissedAsync(r.CompanyId, r.BusinessNeedId, r.RecommendedCompanyId, true, ct);
}
public sealed class RestoreNeedRecommendationHandler(RecommendationReader reader) : IRequestHandler<RestoreNeedRecommendationCommand, Unit>
{
    public Task<Unit> Handle(RestoreNeedRecommendationCommand r, CancellationToken ct) =>
        reader.SetDismissedAsync(r.CompanyId, r.BusinessNeedId, r.RecommendedCompanyId, false, ct);
}
