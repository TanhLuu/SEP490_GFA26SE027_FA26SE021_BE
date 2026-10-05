namespace BizConnect.CompanyMembership.Domain.Entities;

// Later workflows must check Membership and Tag belong to the same Tenant.
public sealed class MembershipTagAssignment
{
    public Guid MembershipId { get; set; }
    public Guid MembershipTagId { get; set; }
    public Guid AssignedByAccountId { get; set; }
    public DateTimeOffset AssignedAt { get; set; }
}
