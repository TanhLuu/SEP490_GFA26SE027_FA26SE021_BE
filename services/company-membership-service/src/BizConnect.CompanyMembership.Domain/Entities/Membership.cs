using BizConnect.CompanyMembership.Domain.Enums;

namespace BizConnect.CompanyMembership.Domain.Entities;

// A Membership is one Company–Tenant relationship; billing remains an external reference.
public sealed class Membership : IVersionedEntity
{
    public Guid MembershipId { get; set; }
    public Guid TenantId { get; set; }
    public Guid CompanyId { get; set; }
    public Guid? PackageId { get; set; }
    public MembershipSourceType SourceType { get; set; }
    public Guid? SourceId { get; set; }
    public MembershipStatus Status { get; set; }
    public DateTimeOffset? StartsAt { get; set; }
    public DateTimeOffset? EndsAt { get; set; }
    public DateTimeOffset? ActivatedAt { get; set; }
    public Guid? BillingInvoiceId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public long Version { get; set; }
}
