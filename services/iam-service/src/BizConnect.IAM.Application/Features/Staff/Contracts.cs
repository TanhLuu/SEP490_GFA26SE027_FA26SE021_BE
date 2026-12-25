using BizConnect.IAM.Application.Features.Authorization;
using BizConnect.IAM.Domain.Enums;

namespace BizConnect.IAM.Application.Features.Staff;

public sealed class CreateStaffAccountRequest
{
    public string Email { get; init; } = "";
    public string DisplayName { get; init; } = "";
    public string? Phone { get; init; }
    public Guid RoleId { get; init; }
    public ScopeType TargetScopeType { get; init; }
    public Guid TargetScopeId { get; init; }
}
public sealed class StaffScopeRequest
{
    public ScopeType TargetScopeType { get; init; }
    public Guid TargetScopeId { get; init; }
}
public sealed class ReinstateStaffRequest
{
    public Guid RoleId { get; init; }
    public ScopeType TargetScopeType { get; init; }
    public Guid TargetScopeId { get; init; }
}
/// <summary>Moves a Staff member to another role of the association in one step.</summary>
public sealed class ChangeStaffRoleRequest
{
    public Guid AssignmentId { get; init; }
    public Guid RoleId { get; init; }
    public ScopeType TargetScopeType { get; init; }
    public Guid TargetScopeId { get; init; }
    /// <summary>Version of the current role assignment.</summary>
    public long? Version { get; init; }
}
/// <summary>Removes a Staff member's lost second factor and sends a temporary password to their current e-mail.</summary>
public sealed class ResetStaffMfaRequest
{
    public ScopeType TargetScopeType { get; init; }
    public Guid TargetScopeId { get; init; }
    public string Reason { get; init; } = "";
}
/// <summary>Corrects the e-mail of a Staff account that has never been used.</summary>
public sealed class UpdateStaffEmailRequest
{
    public string Email { get; init; } = "";
    public ScopeType TargetScopeType { get; init; }
    public Guid TargetScopeId { get; init; }
}
/// <summary>EmailSent=false: the account exists but the temporary password was not accepted for delivery; reissue it.</summary>
public sealed record StaffAccountResult(Guid AccountId, Guid AssignmentId, bool EmailSent);
/// <summary>One Staff member as their association sees them. AwaitingFirstPassword: still on the emailed temporary password.
/// Assignments: their roles in this scope, oldest first; Permissions: what the current (or last) role allows.</summary>
public sealed record StaffAccountDetail(Guid AccountId, string DisplayName, string Email, string? Phone, string AccountStatus,
    DateTimeOffset CreatedAt, string? CreatedByName, bool AwaitingFirstPassword, DateTimeOffset? LastSignInAt,
    IReadOnlyList<AssignmentView> Assignments, IReadOnlyList<PermissionView> Permissions);
