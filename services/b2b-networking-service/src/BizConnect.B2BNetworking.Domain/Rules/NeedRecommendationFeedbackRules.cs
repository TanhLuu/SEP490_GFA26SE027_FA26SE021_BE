using BizConnect.B2BNetworking.Domain.Entities;

namespace BizConnect.B2BNetworking.Domain.Rules;

public static class NeedRecommendationFeedbackRules
{
    public static NeedRecommendationFeedback Create(Guid businessNeedId, Guid companyId, DateTimeOffset now) =>
        businessNeedId == Guid.Empty || companyId == Guid.Empty
            ? throw new ArgumentException("Recommendation feedback subject is required.")
            : new() { BusinessNeedId = businessNeedId, RecommendedCompanyId = companyId, FirstRecommendedAt = now.ToUniversalTime() };
    public static void Dismiss(this NeedRecommendationFeedback needRecommendationFeedback, DateTimeOffset now) => needRecommendationFeedback.DismissedAt ??= now.ToUniversalTime();
    public static void Restore(this NeedRecommendationFeedback needRecommendationFeedback) => needRecommendationFeedback.DismissedAt = null;
    public static void MarkSeen(this NeedRecommendationFeedback needRecommendationFeedback, DateTimeOffset now) => needRecommendationFeedback.SeenAt ??= now.ToUniversalTime();
}
