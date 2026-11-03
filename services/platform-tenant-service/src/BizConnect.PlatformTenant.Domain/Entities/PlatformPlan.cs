
using BizConnect.PlatformTenant.Domain.Enums;

namespace BizConnect.PlatformTenant.Domain.Entities;

public sealed class PlatformPlan
{
    public Guid PlanId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public CatalogStatus Status { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public List<PlanVersion> Versions { get; set; } = [];
}
