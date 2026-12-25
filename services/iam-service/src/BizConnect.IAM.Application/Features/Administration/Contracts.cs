using BizConnect.IAM.Application.Common;
using BizConnect.IAM.Application.Features.Authorization;
using BizConnect.IAM.Domain.Enums;

namespace BizConnect.IAM.Application.Features.Administration;

public sealed class AdminActionRequest : VersionRequest { public string Reason { get; init; } = ""; }
public sealed record AdminAccountView(Guid AccountId, string Email, string DisplayName, string? Phone, string Status,
    bool EmailVerified, string CreationSource, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt, long Version,
    DateTimeOffset? LastSuccessfulLoginAt, bool MfaEnabled, int ActiveSessionCount,
    string? StatusReason = null, DateTimeOffset? StatusChangedAt = null, string? StatusChangedByName = null);
/// <summary>One administrator action on an account, read back from the account's own audit Outbox events: who, when,
/// why and the status before and after. Status is null for actions that keep it (forced sign-out).</summary>
public sealed record AccountStatusHistoryEntry(Guid EventId, string Action, DateTimeOffset OccurredAt, Guid? ActorAccountId,
    string? ActorName, string? Reason, string? PreviousStatus, string? Status);
/// <summary>IsStaff: the newest role is an association's own Staff role, so the association replaces the person itself.</summary>
public sealed record AdminAccountDetail(AdminAccountView Account, int FailedLoginCount, DateTimeOffset? LockedUntil,
    DateTimeOffset? LastFailedLoginAt, DateTimeOffset? LastMfaFailureAt, IReadOnlyList<string> EffectiveSystemRoles,
    IReadOnlyList<Guid>? SoleAdministratorOfTenants = null, bool IsStaff = false);
/// <summary>Hands an account over to a new person: new email and name, temporary password, no MFA or sessions.</summary>
public sealed class AccountHandoverRequest : VersionRequest
{
    public string Reason { get; init; } = "";
    public string Email { get; init; } = "";
    public string DisplayName { get; init; } = "";
}
public sealed record AccountHandoverResult(AdminAccountView Account, bool EmailAccepted);
/// <summary>EmailAccepted=false: the reset is done but the temporary password was not accepted for delivery; the holder uses "forgot password".</summary>
public sealed record MfaResetResult(AdminAccountView Account, bool EmailAccepted);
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
            (AccountStatus.ACTIVE or AccountStatus.PENDING_VERIFICATION, "suspend") => AccountStatus.SUSPENDED,
            (AccountStatus.SUSPENDED, "reactivate") => verified ? AccountStatus.ACTIVE : AccountStatus.PENDING_VERIFICATION,
            _ => throw new IamException("INVALID_ACCOUNT_STATE_TRANSITION", ErrorKind.Conflict)
        };
        return target;
    }
    public static string Reason(string? reason)
    {
        if (string.IsNullOrWhiteSpace(reason)) throw new IamException("ADMIN_REASON_REQUIRED");
        return RoleActions.Reason(reason)!;
    }
}
