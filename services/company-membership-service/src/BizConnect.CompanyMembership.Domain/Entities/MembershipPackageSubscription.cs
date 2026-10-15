namespace BizConnect.CompanyMembership.Domain.Entities;

public sealed class MembershipPackageSubscription
{
    public Guid SubscriptionId { get; set; }
    public Guid MembershipId { get; set; }
    public Guid PackageVersionId { get; set; }
    public Guid ClientRequestId { get; set; }
    public Guid? BillingInvoiceId { get; set; }
    public string Status { get; set; } = "PENDING";
    public DateTimeOffset DueAt { get; set; }
    public DateTimeOffset? StartsAt { get; set; }
    public DateTimeOffset? EndsAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}
