using BizConnect.IAM.Application.Common;
using BizConnect.IAM.Application.Features.Authorization;
using BizConnect.IAM.Domain.Enums;

namespace BizConnect.IAM.Application.Features.Administration;

public sealed class AdminActionRequest : VersionRequest { public string Reason { get; init; } = ""; }
public sealed record AdminAccountView(Guid AccountId, string Email, string DisplayName, string? Phone, string Status,
    bool EmailVerified, string CreationSource, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt, long Version,
    DateTimeOffset? LastSuccessfulLoginAt, bool MfaEnabled, int ActiveSessionCount);
public sealed record AdminAccountDetail(AdminAccountView Account, int FailedLoginCount, DateTimeOffset? LockedUntil,
    DateTimeOffset? LastFailedLoginAt, DateTimeOffset? LastMfaFailureAt, IReadOnlyList<string> EffectiveSystemRoles);
public sealed record ForceRevokeResult(Guid AccountId, int RevokedSessionCount, DateTimeOffset OccurredAt);
/// <summary>Explicit operator opt-in selecting an existing verified account; no password or embedded default administrator.</summary>
public sealed class BootstrapSuperAdminOptions
{
    public bool Enabled { get; set; }
    public string Email { get; set; } = "";
    public bool IsValid()
    {
        if (!Enabled) return true;
        try { AccountValidation.Email(Email); return true; } catch (IamException) { return false; }
    }
}
public static class AccountAdministrationRules
{
    public static AccountStatus Transition(AccountStatus status, string action, bool verified)
    {
        var target = (status, action) switch
        {
            (AccountStatus.ACTIVE or AccountStatus.LOCKED, "suspend") => AccountStatus.SUSPENDED,
            (AccountStatus.ACTIVE, "lock") => AccountStatus.LOCKED,
            (AccountStatus.SUSPENDED, "reactivate") => AccountStatus.ACTIVE,
            (AccountStatus.LOCKED, "unlock") => AccountStatus.ACTIVE,
            (AccountStatus.ACTIVE or AccountStatus.LOCKED or AccountStatus.SUSPENDED or AccountStatus.PENDING_VERIFICATION, "deactivate") => AccountStatus.DEACTIVATED,
            _ => throw new IamException("INVALID_ACCOUNT_STATE_TRANSITION", ErrorKind.Conflict)
        };
        if (target == AccountStatus.ACTIVE && !verified) throw new IamException("ACCOUNT_NOT_VERIFIED");
        return target;
    }
    public static string Reason(string? reason)
    {
        if (string.IsNullOrWhiteSpace(reason)) throw new IamException("ADMIN_REASON_REQUIRED");
        return RoleManagementService.Reason(reason)!;
    }
}
