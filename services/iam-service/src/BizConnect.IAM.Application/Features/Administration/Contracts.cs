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
/// <summary>Explicit first-run inputs from a secret provider; never adopts an existing account or supplies default credentials.</summary>
public sealed class BootstrapSuperAdminOptions
{
    public bool Enabled { get; set; }
    public string Email { get; set; } = "";
    public string InitialPassword { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public void Validate(PasswordPolicy policy)
    {
        try
        {
            AccountValidation.Email(Email);
            AccountValidation.Profile(DisplayName, null);
            policy.Validate(InitialPassword);
        }
        catch (IamException)
        {
            // No value or inner exception may leak operator configuration.
            throw new InvalidOperationException("SUPER_ADMIN bootstrap requires a valid email, display name and initial password meeting the IAM password policy.");
        }
    }
}
public enum BootstrapSuperAdminResult { ExistingAdmin, Disabled, Created }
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
