using BizConnect.CompanyMembership.Domain.Enums;

namespace BizConnect.CompanyMembership.Domain.Entities;

// Snapshot fields preserve the evaluated requirements after catalog changes.
public sealed class MembershipApplicationRequirement
{
    public Guid ApplicationRequirementId { get; set; }
    public Guid ApplicationId { get; set; }
    public Guid RequirementId { get; set; }
    public string RequirementCodeSnapshot { get; set; } = string.Empty;
    public string RequirementNameSnapshot { get; set; } = string.Empty;
    public RequirementType RequirementTypeSnapshot { get; set; }
    public bool IsRequiredSnapshot { get; set; }
    public string? ResponseText { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}
