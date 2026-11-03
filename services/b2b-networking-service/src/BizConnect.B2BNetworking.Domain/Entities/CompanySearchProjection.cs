
namespace BizConnect.B2BNetworking.Domain.Entities;

public sealed class CompanySearchProjection
{
    public Guid CompanyId { get; set; }
    public string DisplayName { get; set; } = "";
    public string? Description { get; set; }
    public string? LogoObjectKey { get; set; }
    public string Status { get; set; } = "";
    public long SourceVersion { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}
