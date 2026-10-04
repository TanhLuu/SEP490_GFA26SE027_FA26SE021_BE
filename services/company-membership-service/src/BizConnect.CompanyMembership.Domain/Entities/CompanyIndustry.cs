namespace BizConnect.CompanyMembership.Domain.Entities;

public sealed class CompanyIndustry
{
    public Guid CompanyId { get; set; }
    public Guid IndustryId { get; set; }
    public bool IsPrimary { get; set; }
}
