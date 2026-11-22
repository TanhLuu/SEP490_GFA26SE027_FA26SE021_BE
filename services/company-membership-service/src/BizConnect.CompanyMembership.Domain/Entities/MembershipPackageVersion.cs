namespace BizConnect.CompanyMembership.Domain.Entities;

// Purchased terms always reference this immutable offer, never the mutable catalog.
public sealed class MembershipPackageVersion : IPackageAllowances
{
    public Guid PackageVersionId { get; set; }
    public Guid PackageId { get; set; }
    public int Version { get; set; }
    public string Name { get; set; } = "";
    public string? Description { get; set; }
    public long? AiQuestionsPerMonth { get; set; }
    public long? ConnectionRequestsPerMonth { get; set; }
    public long? MeetingRequestsPerMonth { get; set; }
    public long? MaxOpenBusinessNeeds { get; set; }
    public decimal Price { get; set; }
    public string BillingCycle { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; }
}
