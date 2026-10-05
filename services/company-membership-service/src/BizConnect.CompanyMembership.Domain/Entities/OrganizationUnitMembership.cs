using BizConnect.CompanyMembership.Domain.Enums;

namespace BizConnect.CompanyMembership.Domain.Entities;

public sealed class OrganizationUnitMembership
{
    public Guid OrganizationUnitId { get; set; }
    public Guid MembershipId { get; set; }
    public DateTimeOffset JoinedAt { get; set; }
    public DateTimeOffset? LeftAt { get; set; }
    public OrganizationUnitMembershipStatus Status { get; set; }
}
