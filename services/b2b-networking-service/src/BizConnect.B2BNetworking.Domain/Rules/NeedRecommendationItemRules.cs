using BizConnect.B2BNetworking.Domain.Entities;

namespace BizConnect.B2BNetworking.Domain.Rules;

public static class NeedRecommendationItemRules
{
    internal static NeedRecommendationItem Create(Guid businessNeedId, Guid tenantId, Guid companyId, double score, long sourceVersion,
        string scoreKind = "LEXICAL_FTS", Guid? matchedPostId = null, long? matchedPostVersion = null)
    {
        var item = new NeedRecommendationItem { BusinessNeedId = businessNeedId, TenantId = tenantId, CompanyId = companyId };
        item.Update(score, sourceVersion, scoreKind, matchedPostId, matchedPostVersion);
        return item;
    }

    internal static void Update(this NeedRecommendationItem item, double score, long sourceVersion, string scoreKind = "LEXICAL_FTS",
        Guid? matchedPostId = null, long? matchedPostVersion = null)
    {
        if (scoreKind is not ("LEXICAL_FTS" or "EMBEDDING_COSINE")) throw new ArgumentException("Invalid recommendation score kind.");
        item.MatchedPostId = matchedPostId; item.MatchedPostVersion = matchedPostVersion; item.ScoreKind = scoreKind;
        item.LexicalScore = score; item.CandidateSourceVersion = sourceVersion;
    }
}
