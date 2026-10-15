namespace BizConnect.CompanyMembership.Domain.Entities;

// Purchased terms always reference this immutable offer, never the mutable catalog.
public sealed class MembershipPackageVersion
{
    public Guid PackageVersionId { get; set; }
    public Guid PackageId { get; set; }
    public int Version { get; set; }
    public string Name { get; set; } = "";
    public string? Description { get; set; }
    public string Benefits { get; set; } = "";
    [System.ComponentModel.DataAnnotations.Schema.NotMapped]
    public IReadOnlyList<MembershipPackageVersionBenefit> BenefitLimits { get; set; } = [];
    public decimal Price { get; set; }
    public string BillingCycle { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; }
}
