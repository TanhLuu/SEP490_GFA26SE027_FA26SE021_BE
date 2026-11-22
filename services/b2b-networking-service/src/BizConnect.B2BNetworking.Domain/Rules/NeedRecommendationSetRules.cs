using BizConnect.B2BNetworking.Domain.Entities;

namespace BizConnect.B2BNetworking.Domain.Rules;

public static class NeedRecommendationSetRules
{
    public static NeedRecommendationSet Create(Guid businessNeedId, Guid tenantId, DateTimeOffset now)
    {
        if (businessNeedId == Guid.Empty || tenantId == Guid.Empty) throw new ArgumentException("Recommendation subject is required.");
        var set = new NeedRecommendationSet { BusinessNeedId = businessNeedId, TenantId = tenantId };
        set.Start(now);
        return set;
    }
    public static void Complete(this NeedRecommendationSet needRecommendationSet, long subjectVersion, string candidateSetVersion, Guid? runId,
        IReadOnlyList<RecommendedCompany> companies, DateTimeOffset now)
    {
        RecommendationItems.Replace(needRecommendationSet.Items, companies, x => x.CompanyId, (x, c) => x.Update(c.LexicalScore, c.CandidateSourceVersion, c.ScoreKind, c.MatchedPostId, c.MatchedPostVersion),
            c => NeedRecommendationItemRules.Create(needRecommendationSet.BusinessNeedId, needRecommendationSet.TenantId, c.CompanyId, c.LexicalScore, c.CandidateSourceVersion, c.ScoreKind, c.MatchedPostId, c.MatchedPostVersion));
        needRecommendationSet.Succeed(subjectVersion, candidateSetVersion, runId, now);
    }
}
