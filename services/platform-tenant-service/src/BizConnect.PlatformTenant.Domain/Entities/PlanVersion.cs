
using BizConnect.PlatformTenant.Domain.Enums;

namespace BizConnect.PlatformTenant.Domain.Entities;

public sealed class PlanVersion
{
    public Guid PlanVersionId { get; set; }
    public Guid PlanId { get; set; }
    public int VersionNo { get; set; }
    public decimal PriceAmount { get; set; }
    public BillingPeriod BillingPeriod { get; set; }
    public DateTimeOffset EffectiveFrom { get; set; }
    public DateTimeOffset? EffectiveTo { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public PlatformPlan Plan { get; set; } = null!;
    public List<PlanVersionFeature> Features { get; set; } = [];
    public List<PlanVersionQuota> Quotas { get; set; } = [];
    // NULL marks a legacy purchased version; [] is an explicit policy with no models.
    public string? AiModelPolicyJson { get; set; }
}
