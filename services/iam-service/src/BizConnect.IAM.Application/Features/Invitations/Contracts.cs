using BizConnect.IAM.Application.Common;
using BizConnect.IAM.Domain.Enums;

namespace BizConnect.IAM.Application.Features.Invitations;

/// <summary>Bounded invitation lifetime and resend cooldown; longer-lived invitations still revalidate grantor authority at acceptance.</summary>
public sealed class AccessInvitationOptions
{
    public TimeSpan Lifetime { get; set; } = TimeSpan.FromDays(7);
    public TimeSpan ResendCooldown { get; set; } = TimeSpan.FromMinutes(5);
    public bool IsValid() => Lifetime > TimeSpan.Zero && Lifetime <= TimeSpan.FromDays(30) && ResendCooldown >= TimeSpan.Zero && ResendCooldown < Lifetime;
}
public sealed class CreateInvitationRequest
{
    public string InviteeEmail { get; init; } = "";
    public Guid RoleId { get; init; }
    public ScopeType TargetScopeType { get; init; }
    public Guid TargetScopeId { get; init; }
}
// Secret-bearing DTOs are classes so generated ToString cannot disclose their contents.
public sealed class InvitationTokenRequest { public string Token { get; init; } = ""; }
public sealed class RegisterInvitationRequest
{
    public string Token { get; init; } = "";
    public string Password { get; init; } = "";
    public string DisplayName { get; init; } = "";
    public string? Phone { get; init; }
}
public sealed record InvitationView(Guid InvitationId, Guid InviterAccountId, string InviteeEmail, Guid RoleId,
    ScopeType TargetScopeType, Guid TargetScopeId, string Status, DateTimeOffset ExpiresAt, DateTimeOffset CreatedAt,
    Guid? AcceptedByAccountId, DateTimeOffset? AcceptedAt, DateTimeOffset? CancelledAt, long Version);
public sealed record InvitationRole(string Code, string Name);
public sealed record InvitationInspection(bool Valid, string InviteeEmail, InvitationRole Role, ScopeType TargetScopeType,
    Guid TargetScopeId, DateTimeOffset ExpiresAt, bool AccountExists);
public sealed record InvitationAcceptance(Guid InvitationId, Guid AccountId, Guid AssignmentId, bool AccountCreated);

public static class InvitationRules
{
    public static AccessInvitationTargetScopeType Target(ScopeType type, Guid id)
    {
        if (id == Guid.Empty) throw new IamException("INVALID_ASSIGNMENT_SCOPE");
        // IAM invites Association Staff; Company membership invitations belong to Company & Membership.
        return type switch { ScopeType.TENANT => AccessInvitationTargetScopeType.TENANT, ScopeType.UNIT => AccessInvitationTargetScopeType.UNIT,
            _ => throw new IamException("INVALID_ASSIGNMENT_SCOPE") };
    }
    public static ScopeType Scope(AccessInvitationTargetScopeType type) => type switch
    { AccessInvitationTargetScopeType.TENANT => ScopeType.TENANT, AccessInvitationTargetScopeType.UNIT => ScopeType.UNIT,
        AccessInvitationTargetScopeType.COMPANY => ScopeType.COMPANY, _ => (ScopeType)(-1) };
}
