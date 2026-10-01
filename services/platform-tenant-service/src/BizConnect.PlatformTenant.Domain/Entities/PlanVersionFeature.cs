using BizConnect.PlatformTenant.Domain.Common;

namespace BizConnect.PlatformTenant.Domain.Entities;

public sealed class PlanVersionFeature
{
    private PlanVersionFeature()
    {
    }

    internal PlanVersionFeature(Guid planVersionId, Guid featureId, bool isEnabled)
    {
        Guard.NotEmpty(planVersionId, nameof(PlanVersionId));
        Guard.NotEmpty(featureId, nameof(FeatureId));
        PlanVersionId = planVersionId;
        FeatureId = featureId;
        IsEnabled = isEnabled;
    }

    public Guid PlanVersionId { get; private set; }

    public Guid FeatureId { get; private set; }

    public bool IsEnabled { get; private set; }

    public PlanVersion PlanVersion { get; private set; } = null!;

    public FeatureDefinition Feature { get; private set; } = null!;
}
