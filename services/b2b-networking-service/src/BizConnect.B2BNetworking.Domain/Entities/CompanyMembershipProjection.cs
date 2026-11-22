
namespace BizConnect.B2BNetworking.Domain.Entities;

public sealed class CompanyMembershipProjection
{
    public Guid MembershipId { get; set; }
    public Guid TenantId { get; set; }
    public Guid CompanyId { get; set; }
    public Guid? PackageId { get; set; }
    public string Status { get; set; } = "";
    public long SourceVersion { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}
