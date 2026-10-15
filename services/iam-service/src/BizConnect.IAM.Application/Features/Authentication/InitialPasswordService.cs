using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Application.Common;
using BizConnect.IAM.Application.Features.Accounts;
using BizConnect.IAM.Domain.Enums;

namespace BizConnect.IAM.Application.Features.Authentication;

public sealed class InitialPasswordRequest
{
    public string ChallengeToken { get; init; } = "";
    public string NewPassword { get; init; } = "";
}

/// <summary>Consumes a password-verified, purpose-bound pending login without ever issuing an access token.</summary>
public sealed class InitialPasswordService(IAccountLifecycleStore accounts, IAuthenticationStore authentication,
    IMfaChallengeTokens challenges, IPasswordHasher passwords, PasswordPolicy policy,
    AccountLifecycleService lifecycle, TimeProvider clock)
{
    public Task CompleteAsync(InitialPasswordRequest request, CancellationToken ct = default)
    {
        var identity = challenges.Validate(request.ChallengeToken, "PASSWORD_CHANGE");
        policy.Validate(request.NewPassword);
        return accounts.TransactionAsync(async cancel =>
        {
            var account = await accounts.LockAccountAsync(identity.AccountId, cancel);
            var credential = await accounts.CredentialAsync(identity.AccountId, cancel);
            var state = await accounts.SecurityAsync(identity.AccountId, cancel);
            var session = await authentication.SessionAsync(identity.AccountId, identity.SessionId, cancel);
            var now = clock.GetUtcNow();
            if (account?.Status != AccountStatus.ACTIVE || account.EmailVerifiedAt is null || credential is null ||
                !credential.MustChangePassword || state?.SecurityStamp != identity.SecurityStamp || session is null ||
                session.RevokedAt is not null || session.MfaVerifiedAt is not null ||
                session.IdleExpiresAt <= now || session.AbsoluteExpiresAt <= now)
                throw Invalid();
            if (session.DeviceId is { } deviceId)
            {
                var device = await authentication.DeviceAsync(account.AccountId, deviceId, cancel);
                if (device is null || device.RevokedAt is not null) throw Invalid();
            }
            if (passwords.Verify(credential.PasswordHash, request.NewPassword) != PasswordVerification.Failed)
                throw new IamException("PASSWORD_UNCHANGED");
            // The account lock, flag clearing and all-session revocation make this challenge one-use.
            await lifecycle.CompleteInitialPasswordAsync(account, request.NewPassword, now, cancel);
            return true;
        }, ct);
    }
    private static IamException Invalid() => new("MFA_CHALLENGE_INVALID", ErrorKind.Unauthorized);
}
