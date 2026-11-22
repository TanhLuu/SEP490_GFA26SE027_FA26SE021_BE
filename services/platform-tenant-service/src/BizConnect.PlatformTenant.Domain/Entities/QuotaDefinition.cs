

namespace BizConnect.PlatformTenant.Domain.Entities;

public sealed class QuotaDefinition
{
    public Guid QuotaId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Unit { get; set; } = string.Empty;
    public string? Description { get; set; }
    public List<PlanVersionQuota> PlanVersions { get; set; } = [];
}
