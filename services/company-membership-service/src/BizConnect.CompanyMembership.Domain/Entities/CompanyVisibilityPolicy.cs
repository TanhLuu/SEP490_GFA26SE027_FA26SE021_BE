using BizConnect.CompanyMembership.Domain.Enums;

namespace BizConnect.CompanyMembership.Domain.Entities;

public sealed class CompanyVisibilityPolicy
{
    public Guid VisibilityPolicyId { get; set; }
    public Guid CompanyId { get; set; }
    public VisibilityResourceType ResourceType { get; set; }
    public VisibilityLevel VisibilityLevel { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}
