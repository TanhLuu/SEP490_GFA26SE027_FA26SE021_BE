using BizConnect.IAM.Domain.Enums;

namespace BizConnect.IAM.Domain.Entities;

/// <summary>Email-bound Association Staff invitation containing only a bearer-token hash; distinct from Company membership invitations.</summary>
public sealed class AccessInvitation
{
    public Guid InvitationId { get; set; }
    public Guid InviterAccountId { get; set; }
    public required string InviteeEmail { get; set; }
    public Guid RoleId { get; set; }
    public AccessInvitationTargetScopeType TargetScopeType { get; set; }
    public Guid TargetScopeId { get; set; }
    public required byte[] TokenHash { get; set; }
    public AccessInvitationStatus Status { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
    public Guid? AcceptedByAccountId { get; set; }
    public DateTimeOffset? AcceptedAt { get; set; }
    public DateTimeOffset? CancelledAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public long Version { get; set; } = 0L;
}
