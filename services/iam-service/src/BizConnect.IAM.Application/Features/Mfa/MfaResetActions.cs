using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Application.Common;
using BizConnect.IAM.Domain.Entities;
using BizConnect.IAM.Domain.Enums;

namespace BizConnect.IAM.Application.Features.Mfa;

/// <summary>Removes a lost second factor for the account's own holder, who lost both the authenticator app and the recovery codes.</summary>
/// <remarks>An administrator only starts the reset: the old password stops working and a temporary one goes to the email
/// already on the account, so whoever talks an administrator into a reset still needs that mailbox. The holder then sets
/// a new password and, when the role requires MFA, enrolls again before receiving a session.</remarks>
public sealed class MfaResetActions(IAccountLifecycleStore accounts, IMfaStore factors, IProvisioningLookups lookups,
    IPasswordHasher passwords, PasswordPolicy policy, IAdministratorWelcomeSender sender)
{
    public const string EventType = "MfaResetByAdministrator";

    /// <summary>Runs inside the caller's transaction, after it has checked who may reset whom. Returns the temporary password.</summary>
    public async Task<string> ResetAsync(Account account, DateTimeOffset now, CancellationToken ct)
    {
        await RemoveFactorAsync(account, now, ct);
        var credential = await accounts.CredentialAsync(account.AccountId, ct) ?? throw NotEligible();
        var password = TemporaryPassword.Generate(policy);
        credential.PasswordHash = passwords.HashPassword(password); credential.Algorithm = passwords.Algorithm;
        credential.PasswordChangedAt = now; credential.MustChangePassword = true;
        credential.CredentialVersion = checked(credential.CredentialVersion + 1);
        await accounts.InvalidateAsync(account.AccountId, AccountActionTokenPurpose.PASSWORD_RESET, now, ct);
        return password;
    }

    /// <summary>Revokes the factor (its recovery codes stop with it) and ends every session; the password is kept.</summary>
    public async Task RemoveFactorAsync(Account account, DateTimeOffset now, CancellationToken ct)
    {
        if (account.Status != AccountStatus.ACTIVE || account.EmailVerifiedAt is null) throw NotEligible();
        if (await factors.ActiveAsync(account.AccountId, ct) is null) throw new IamException("MFA_NOT_ENABLED", ErrorKind.Conflict);
        var state = await accounts.SecurityAsync(account.AccountId, ct) ?? throw NotEligible();
        await lookups.RevokeMfaFactorsAsync(account.AccountId, now, ct);
        state.SecurityStamp = Guid.NewGuid(); state.FailedLoginCount = 0; state.LockedUntil = null;
        state.UpdatedAt = account.UpdatedAt = now;
        await accounts.RevokeSessionsAsync(account.AccountId, now, ct);
    }

    /// <summary>Sends the temporary password after commit; false when the provider did not accept it.</summary>
    public async Task<bool> DeliverAsync(Account account, string password, CancellationToken ct)
    {
        try { return await sender.SendMfaResetAsync(Guid.NewGuid(), account.AccountId, account.Email, account.DisplayName, password, ct); }
        catch (Exception) { return false; /* Provider exceptions may echo the password; "forgot password" still reaches the same mailbox. */ }
    }

    private static IamException NotEligible() => new("ACCOUNT_NOT_ELIGIBLE", ErrorKind.Conflict);
}
