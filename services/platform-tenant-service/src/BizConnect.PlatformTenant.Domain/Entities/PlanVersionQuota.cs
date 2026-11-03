

namespace BizConnect.PlatformTenant.Domain.Entities;

public sealed class PlanVersionQuota
{
    public Guid PlanVersionId { get; set; }
    public Guid QuotaId { get; set; }
    public decimal LimitValue { get; set; }
    public PlanVersion PlanVersion { get; set; } = null!;
    public QuotaDefinition Quota { get; set; } = null!;
}
