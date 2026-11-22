

using BizConnect.PlatformTenant.Domain.Entities;

namespace BizConnect.PlatformTenant.Domain.Rules;

public static class PlanVersionFeatureRules
{
    internal static PlanVersionFeature New(Guid planVersionId, Guid featureId)
    {
        var created = new PlanVersionFeature();
        created.InitializeNew(planVersionId, featureId);
        return created;
    }
    private static void InitializeNew(this PlanVersionFeature planVersionFeature, Guid planVersionId, Guid featureId)
    {
        Guard.NotEmpty(planVersionId, nameof(planVersionFeature.PlanVersionId));
        Guard.NotEmpty(featureId, nameof(planVersionFeature.FeatureId));
        planVersionFeature.PlanVersionId = planVersionId;
        planVersionFeature.FeatureId = featureId;
    }
}
