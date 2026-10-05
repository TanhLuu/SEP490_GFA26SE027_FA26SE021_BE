namespace BizConnect.CompanyMembership.Domain.Entities;

public sealed class MembershipTierBenefit
{
    public Guid TierBenefitId { get; set; }
    public Guid TierId { get; set; }
    public string BenefitName { get; set; } = string.Empty;
    public string? Description { get; set; }
    public int SortOrder { get; set; }
}
