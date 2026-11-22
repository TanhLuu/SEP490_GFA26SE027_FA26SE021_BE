using BizConnect.CompanyMembership.Domain.Enums;

namespace BizConnect.CompanyMembership.Domain.Entities;

public sealed class MembershipPackage : IPackageAllowances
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
    [System.ComponentModel.DataAnnotations.Schema.NotMapped]
    public long? AiQuestionsPerMonth { get; set; }
    [System.ComponentModel.DataAnnotations.Schema.NotMapped]
    public long? ConnectionRequestsPerMonth { get; set; }
    [System.ComponentModel.DataAnnotations.Schema.NotMapped]
    public long? MeetingRequestsPerMonth { get; set; }
    [System.ComponentModel.DataAnnotations.Schema.NotMapped]
    public long? MaxOpenBusinessNeeds { get; set; }
    /// <summary>Promotion running now on this package (listings only).</summary>
    [System.ComponentModel.DataAnnotations.Schema.NotMapped]
    public PackagePromotionOffer? Promotion { get; set; }
    public ActiveStatus Status { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}
