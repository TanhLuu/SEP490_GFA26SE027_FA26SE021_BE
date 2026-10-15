using BizConnect.CompanyMembership.Domain.Enums;

namespace BizConnect.CompanyMembership.Domain.Entities;

// Invitation for an existing company to apply for Association membership.
public sealed class MembershipInvitation
{
    public Guid InvitationId { get; set; }
    public Guid TenantId { get; set; }
    public Guid CompanyId { get; set; }
    public Guid? ProposedPackageId { get; set; }
    public Guid InvitedByAccountId { get; set; }
    public MembershipInvitationStatus Status { get; set; }
    public DateTimeOffset? ExpiresAt { get; set; }
    public Guid? RespondedByAccountId { get; set; }
    public DateTimeOffset? RespondedAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}
