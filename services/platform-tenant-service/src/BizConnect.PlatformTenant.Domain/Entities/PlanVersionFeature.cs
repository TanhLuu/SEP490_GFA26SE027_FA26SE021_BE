

namespace BizConnect.PlatformTenant.Domain.Entities;

public sealed class PlanVersionFeature
{
    public Guid PlanVersionId { get; set; }
    public Guid FeatureId { get; set; }
    public PlanVersion PlanVersion { get; set; } = null!;
    public FeatureDefinition Feature { get; set; } = null!;
}
