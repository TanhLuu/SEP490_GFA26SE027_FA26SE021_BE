
namespace BizConnect.B2BNetworking.Domain.Entities;

public sealed class CompanyIndustryProjection
{
    public Guid CompanyId { get; set; }
    public Guid IndustryId { get; set; }
    public string IndustryName { get; set; } = "";
}
