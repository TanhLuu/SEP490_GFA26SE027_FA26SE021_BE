using BizConnect.B2BNetworking.Domain.Rules;
using BizConnect.B2BNetworking.Application.Common;

namespace BizConnect.B2BNetworking.Application.Features.Matching;

public static class MatchingResponseValidation
{
    /// <param name="supplyPlanCandidates">How many top items a sourcing/distribution plan may combine; no plan when null.</param>
    /// <param name="basic">The result comes from <see cref="BasicMatching"/>; an AI answer can never claim its score kind.</param>
    public static RecommendationsView Validate(MatchingContext original, MatchingContext fresh, AiMatchingResult result, int? supplyPlanCandidates = null,
        bool basic = false)
    {
        bool KnownKind(AiCompanyRecommendation x) => basic
            ? x.ScoreKind == BasicMatching.ScoreKind && x.LexicalScore <= 1
            : x.ScoreKind is "LEXICAL_FTS" or "EMBEDDING_COSINE" && !(x.ScoreKind == "EMBEDDING_COSINE" && x.LexicalScore > 1);
        if (result is null || result.Items is null || result.TenantId != original.TenantId ||
            result.SubjectId != original.Subject.SubjectId || result.SubjectType != original.Subject.SubjectType ||
            result.Items.Count > original.TopK || result.Items.Any(x => x is null || x.CompanyId == Guid.Empty ||
                x.Rank < 1 || !double.IsFinite(x.LexicalScore) || x.LexicalScore < 0 || !KnownKind(x)) ||
            result.Items.Select(x => x.CompanyId).Distinct().Count() != result.Items.Count ||
            result.Items.Select(x => x.Rank).Distinct().Count() != result.Items.Count)
            throw new RequestFailure(502, "AI_MATCHING_INVALID_RESPONSE");
        if (fresh.Subject.SubjectVersion != original.Subject.SubjectVersion || fresh.Subject != original.Subject)
            throw new RequestFailure(409, "RECOMMENDATION_CHANGED");
        var originals = original.Candidates.ToDictionary(x => x.CompanyId);
        var allowed = fresh.Candidates.Where(x => originals.ContainsKey(x.CompanyId)).ToDictionary(x => x.CompanyId);
        // A changed/missing post cannot silently become a completed empty list, or acquire a different post's terms.
        if (result.Items.Any(x => allowed.TryGetValue(x.CompanyId, out var company) &&
            (MatchingEvidence.ExactPost(x.MatchedPostId, x.MatchedPostVersion, original.Subject.Classification, company.Posts) is null ||
             MatchingEvidence.ExactPost(x.MatchedPostId, x.MatchedPostVersion, original.Subject.Classification, originals[x.CompanyId].Posts) is null)))
            throw new RequestFailure(409, "RECOMMENDATION_CHANGED");
        var items = result.Items.Where(x => allowed.TryGetValue(x.CompanyId, out var company)
            && MatchingEvidence.ExactPost(x.MatchedPostId, x.MatchedPostVersion, original.Subject.Classification, company.Posts) is not null)
            .OrderBy(x => x.Rank).Select(x =>
        {
            var company = allowed[x.CompanyId];
            var related = MatchingEvidence.ExactPost(x.MatchedPostId, x.MatchedPostVersion, original.Subject.Classification, company.Posts);
            return (View: new CompanyRecommendationView(company.CompanyId, company.DisplayName, company.Description,
                company.Industries, x.Rank, x.LexicalScore, x.ScoreKind, MatchingEvidence.View(related),
                TradeConditions.Evaluate(original.Subject.Classification, original.Subject.Trade, original.Subject.UnitName, related, original.UnitCatalog,
                    original.Subject.Title)), Post: related);
        }).ToArray();
        // Of equally relevant partners, those meeting the trade terms come first; the score shown stays the relevance.
        items = TradeFit.Order(items, x => x.View.LexicalScore, x => x.View.Conditions, TradeFit.IsService(original.Subject))
            .Select((x, index) => (View: x.View with { Rank = index + 1 }, x.Post)).ToArray();
        var plan = !basic && supplyPlanCandidates is { } max ? SupplyPlans.Build(original.Subject,
            items.Where(x => x.Post is not null).Select(x => new SupplyCandidate(x.View.CompanyId, x.View.DisplayName, x.View.Rank, x.Post!, x.View.Conditions ?? [])),
            original.UnitCatalog, max) : null;
        // Uncontracted explanation text is deliberately not surfaced or used as a ranking input.
        return new(original.TenantId, original.Subject.SubjectType, original.Subject.SubjectId,
            basic ? BasicMatching.RankingMethod : items.Any(x => x.View.ScoreKind == "EMBEDDING_COSINE") ? "SEMANTIC_EMBEDDING" : "DETERMINISTIC_LEXICAL", "AVAILABLE",
            items.Select(x => x.View).ToArray(), plan);
    }
}
