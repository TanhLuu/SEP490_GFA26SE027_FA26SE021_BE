using BizConnect.CompanyMembership.Domain.Enums;

namespace BizConnect.CompanyMembership.Domain.Entities;

public sealed class MembershipPackage
{
    public Guid PackageId { get; set; }
    public Guid TenantId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public decimal? Price { get; set; }
    public string? BillingCycle { get; set; }
    public int CurrentVersion { get; set; }
    public Guid? CurrentVersionId { get; set; }
    public string Benefits { get; set; } = "";
    [System.ComponentModel.DataAnnotations.Schema.NotMapped]
    public IReadOnlyList<MembershipPackageVersionBenefit> BenefitLimits { get; set; } = [];
    public ActiveStatus Status { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}
