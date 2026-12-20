using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Application.Features.Matching;
using BizConnect.B2BNetworking.Application.Features.Networking;
using BizConnect.B2BNetworking.Domain.Entities;
using BizConnect.B2BNetworking.Domain.Rules;
using BizConnect.B2BNetworking.Domain.Enums;
using MediatR;

namespace BizConnect.B2BNetworking.Application.Features.Recommendations;

/// <summary>Steps the recommendation use cases share: the stored list as the owner may see it now, and dismissing a partner.</summary>
public sealed class RecommendationActions(IMatchingContextStore matching,
    IRecommendationStore store, MatchingLimits limits, ICurrentActor actor, IClock clock)
{
    public const string Method = "DETERMINISTIC_LEXICAL";
    public const string Explanation = "DEFERRED";
    public const int MaxCountedNeeds = 100;

    public async Task<Unit> SetDismissedAsync(Guid company, Guid needId, Guid recommended, bool dismissed, CancellationToken ct)
    {
        NetworkingExecution.Owner(actor, company);
        if (recommended == Guid.Empty || recommended == company) throw new RequestFailure(400, "INVALID_RECOMMENDED_COMPANY");
        var need = await matching.NeedAsync(company, needId, ct) ?? throw new RequestFailure(404, "MATCHING_NEED_NOT_FOUND");
        await store.SetDismissedAsync(need.BusinessNeedId, recommended, dismissed, clock.UtcNow, ct);
        // Refresh the owner view. Personal feedback must not suppress the reciprocal match.
        await store.MarkNeedDirtyAsync(need.BusinessNeedId, clock.UtcNow, ct);
        return Unit.Value;
    }

    public async Task<StoredRecommendationsView> NeedViewAsync(BusinessNeed need, Guid tenant, int k, CancellationToken ct) =>
        await ViewAsync(RecommendationKey.Need, need.BusinessNeedId, tenant, await store.NeedSetAsync(need.BusinessNeedId, tenant, ct),
            await matching.ExcludedForNeedAsync(need.CompanyId, need.BusinessNeedId, ct),
            await store.FeedbackAsync(need.BusinessNeedId, ct), k, ct, need);

    private async Task<StoredRecommendationsView> ViewAsync(string type, Guid subject, Guid tenant, StoredRecommendationSet? set,
        IReadOnlySet<Guid> excluded, IReadOnlyDictionary<Guid, RecommendationFeedbackState>? feedback, int k, CancellationToken ct, BusinessNeed need)
    {
        if (set is null) return new(tenant, type, subject, Method, Explanation, "PENDING", null, true, null, []);
        var basic = MatchingText.IsBasic(set.CandidateSetVersion);
        if (set.GeneratedAt is not null && !basic && !MatchingText.IsVerified(set.CandidateSetVersion))
        {
            // Do not show old high-similarity items while the durable worker recomputes them.
            return new(tenant, type, subject, Method, Explanation, "PENDING", set.GeneratedAt, true, set.LastErrorCode, []);
        }
        // Hiding is a personal display choice. Do not remove the reciprocal match from the stored set.
        if (feedback is not null)
            excluded = excluded.Concat(feedback.Where(x => x.Value.DismissedAt.HasValue).Select(x => x.Key)).ToHashSet();
        var ids = set.Items.Select(x => x.CompanyId).Where(x => !excluded.Contains(x)).ToArray();
        // Current eligibility wins over the stored list: members who left, were suspended or hid their profile drop out.
        var current = ids.Length == 0 ? new Dictionary<Guid, MatchingCompany>()
            : (await matching.TenantCandidatesAsync(tenant, limits, ids, ct)).ToDictionary(x => x.CompanyId);
        var subjectChanged = set.SubjectVersion is not null && set.SubjectVersion != need.Version;
        var validPosts = current.Values.ToDictionary(x => x.CompanyId, company => company.Posts ?? []);
        bool HasEvidence(RecommendedCompany x) => !subjectChanged && validPosts.TryGetValue(x.CompanyId, out var posts)
            && MatchingEvidence.ExactPost(x.MatchedPostId, x.MatchedPostVersion, need.NeedType.ToString(), posts) is not null;
        var stale = subjectChanged || set.Items.Any(x => current.ContainsKey(x.CompanyId) && !excluded.Contains(x.CompanyId) && !HasEvidence(x));
        var units = await matching.UnitsAsync(ct);
        var subjectView = MatchingEvidence.Subject(need);
        // Every valid stored item (up to MaxTopK) is evaluated; the plan uses them all, the response returns the top k.
        var valid = set.Items.Where(x => current.ContainsKey(x.CompanyId) && !excluded.Contains(x.CompanyId) && HasEvidence(x))
            .OrderByDescending(x => x.LexicalScore).ThenBy(x => x.CompanyId.ToString("D"), StringComparer.Ordinal)
            .Select((x, index) =>
            {
                var company = current[x.CompanyId];
                var state = feedback is not null && feedback.TryGetValue(x.CompanyId, out var found) ? found : null;
                var related = MatchingEvidence.ExactPost(x.MatchedPostId, x.MatchedPostVersion, need.NeedType.ToString(), company.Posts);
                return (View: new StoredCompanyRecommendationView(company.CompanyId, company.DisplayName, company.Description,
                    company.Industries, index + 1, x.LexicalScore,
                    state?.FirstRecommendedAt, state is not null && state.SeenAt is null, x.ScoreKind, MatchingEvidence.View(related),
                    TradeConditions.Evaluate(need.NeedType.ToString(), subjectView.Trade, subjectView.UnitName, related, units, subjectView.Title)), Post: related);
            }).ToArray();
        // Of equally relevant partners, those meeting the trade terms come first; the score shown stays the relevance.
        valid = TradeFit.Order(valid, x => x.View.LexicalScore, x => x.View.Conditions, TradeFit.IsService(subjectView))
            .Select((x, index) => (View: x.View with { Rank = index + 1 }, x.Post)).ToArray();
        var items = valid.Take(k).Select(x => x.View).ToArray();
        var status = set.GeneratedAt is null || stale && items.Length == 0 ? "PENDING" : "READY";
        var plan = status == "PENDING" || basic ? null : SupplyPlans.Build(subjectView,
            valid.Where(x => x.Post is not null).Select(x => new SupplyCandidate(x.View.CompanyId, x.View.DisplayName, x.View.Rank, x.Post!, x.View.Conditions ?? [])),
            units, limits.SupplyPlanCandidates);
        // A basic list is labelled as such even when empty, so it is never shown as AI-verified.
        return new(tenant, type, subject, basic ? BasicMatching.RankingMethod : items.Any(x => x.ScoreKind == "EMBEDDING_COSINE") ? "SEMANTIC_EMBEDDING" : Method,
            "AVAILABLE", status, set.GeneratedAt,
            set.DirtySince is not null || stale, set.LastErrorCode, items, plan);
    }
}
