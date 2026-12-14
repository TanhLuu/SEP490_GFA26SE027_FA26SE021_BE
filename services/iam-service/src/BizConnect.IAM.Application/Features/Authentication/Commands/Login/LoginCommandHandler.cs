using System.Net;
using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Application.Common;
using BizConnect.IAM.Application.Features.Mfa;
using BizConnect.IAM.Domain.Entities;
using BizConnect.IAM.Domain.Enums;
using MediatR;

namespace BizConnect.IAM.Application.Features.Authentication.Commands.Login;

/// <summary>Account-serialized password login.</summary>
/// <remarks>Failure counters commit even when the login is denied. A successful login commits session, refresh hash and
/// event together; a required password change or MFA step returns a purpose-bound challenge instead of tokens.</remarks>
public sealed class LoginCommandHandler(IAccountLifecycleStore accounts, IAuthenticationStore store,
    IPasswordHasher passwords, IDummyPasswordVerifier dummy, ISecureTokenService tokens,
    SessionTokenIssuer issuer, SessionActions sessionActions, LoginSecurityPolicy security, SessionOptions sessions,
    IMfaRequirementEvaluator mfa, IMfaChallengeTokens challenges, TotpOptions totp,
    PasswordPolicyOptions passwordOptions, TimeProvider clock, IAdministrationRoleReader? roles = null) : IRequestHandler<LoginCommand, LoginResult>
{
    private sealed record Outcome(LoginResult? Pair, IamException? Error);

    public async Task<LoginResult> Handle(LoginCommand command, CancellationToken ct)
    {
        var (request, ip) = (command.Request, command.IpAddress);
        if (request.Password is null || request.Password.Length > PasswordPolicyOptions.InputMaximumLength) throw SessionActions.InvalidLogin();
        string email;
        try { email = AccountValidation.Email(request.Email); }
        catch (IamException) { dummy.Verify(request.Password); throw SessionActions.InvalidLogin(); }
        ValidateDevice(request.Device);
        var found = await accounts.FindByEmailAsync(email, ct);
        if (found is null) { dummy.Verify(request.Password); throw SessionActions.InvalidLogin(); }
        var outcome = await accounts.TransactionAsync(async cancel =>
        {
            var account = await accounts.LockAccountAsync(found.AccountId, cancel);
            if (account is null) { dummy.Verify(request.Password); return new Outcome(null, SessionActions.InvalidLogin()); }
            var credential = await accounts.CredentialAsync(account.AccountId, cancel);
            var state = await accounts.SecurityAsync(account.AccountId, cancel);
            if (credential is null || state is null) { dummy.Verify(request.Password); return new Outcome(null, SessionActions.InvalidLogin()); }
            var verified = passwords.Verify(credential.PasswordHash, request.Password);
            var now = clock.GetUtcNow();
            if (verified == PasswordVerification.Failed)
            {
                if (security.Fail(state, now)) sessionActions.Event("AccountTemporarilyLocked", account.AccountId, null, null, "FAILED_LOGIN_THRESHOLD", now);
                // Return an outcome, not an exception: failed-attempt state must commit.
                return new Outcome(null, SessionActions.InvalidLogin());
            }
            var statusError = account.Status switch
            {
                AccountStatus.PENDING_VERIFICATION => "EMAIL_VERIFICATION_REQUIRED",
                AccountStatus.SUSPENDED => "ACCOUNT_SUSPENDED",
                AccountStatus.ACTIVE => account.EmailVerifiedAt is null ? "EMAIL_VERIFICATION_REQUIRED" : null,
                _ => "ACCOUNT_NOT_ELIGIBLE"
            };
            if (statusError is not null) return new Outcome(null, new IamException(statusError, ErrorKind.Forbidden));
            if (security.IsLocked(state, now)) return new Outcome(null, new IamException("ACCOUNT_TEMPORARILY_LOCKED", ErrorKind.Locked));
            // The Business app serves company owners only: administration accounts stop here, with the right
            // password, before an MFA step, a device record or a session exists.
            if (string.Equals(request.Channel, "BUSINESS_MOBILE", StringComparison.Ordinal) && roles is not null &&
                await roles.HoldsAdministrationRoleAsync(account.AccountId, now, cancel))
                return new Outcome(null, new IamException("WEB_ONLY_ACCOUNT", ErrorKind.Forbidden));
            Device? device = null;
            if (!string.IsNullOrEmpty(request.Device?.Identifier))
            {
                var hash = tokens.Hash(request.Device.Identifier);
                device = await store.DeviceAsync(account.AccountId, hash, cancel);
                // Revoking a device is a remote sign-out: its sessions and refresh tokens are already dead, and a
                // correct password (plus any MFA step that follows) admits the device again.
                if (device?.RevokedAt is not null) device.RevokedAt = null;
                if (device is null)
                {
                    device = new Device { DeviceId = Guid.NewGuid(), AccountId = account.AccountId,
                        DeviceIdentifierHash = hash, FirstSeenAt = now };
                    store.Add(device);
                }
                device.LastSeenAt = now;
                device.DeviceName = request.Device.Name?.Trim();
                device.Platform = request.Device.Platform?.Trim();
                device.Browser = request.Device.Browser?.Trim();
            }
            if (verified == PasswordVerification.SuccessRehashNeeded)
            {
                credential.PasswordHash = passwords.HashPassword(request.Password);
                credential.Algorithm = passwords.Algorithm;
            }
            security.Succeed(state, now);
            var requirement = await mfa.EvaluateAsync(account.AccountId, now, cancel);
            if (credential.MustChangePassword || requirement.Requirement != MfaRequirement.None)
            {
                var pending = new Session { SessionId = Guid.NewGuid(), AccountId = account.AccountId,
                    DeviceId = device?.DeviceId, IpAddress = ip, CreatedAt = now, LastSeenAt = now,
                    IdleExpiresAt = now + totp.MfaChallengeLifetime, AbsoluteExpiresAt = now + totp.MfaChallengeLifetime };
                store.Add(pending);
                return new Outcome(challenges.Issue(account.AccountId, pending.SessionId, state.SecurityStamp,
                    credential.MustChangePassword ? "PASSWORD_CHANGE" :
                    requirement.Requirement == MfaRequirement.EnrollmentRequired ? "MFA_ENROLL" : "MFA_VERIFY", now), null);
            }
            return new Outcome(IssueSession(account, state, device, ip, now), null);
        }, ct);
        return outcome.Pair ?? throw outcome.Error!;
    }

    private TokenPair IssueSession(Account account, AccountSecurityState state, Device? device, IPAddress? ip, DateTimeOffset now)
    {
        var absolute = now + sessions.AbsoluteLifetime;
        var session = new Session { SessionId = Guid.NewGuid(), AccountId = account.AccountId,
            DeviceId = device?.DeviceId, IpAddress = ip, CreatedAt = now, LastSeenAt = now,
            AbsoluteExpiresAt = absolute, IdleExpiresAt = SessionActions.Min(now + sessions.IdleTimeout, absolute) };
        store.Add(session);
        var pair = issuer.Issue(session, state, null, now);
        sessionActions.Event("AccountLoggedIn", account.AccountId, session.SessionId, device?.DeviceId, "PASSWORD", now);
        return pair;
    }

    private static void ValidateDevice(LoginDevice? device)
    {
        if (device is null) return;
        if (device.Identifier?.Length > 512 || device.Name?.Length > 150 || device.Platform?.Length > 50 || device.Browser?.Length > 80)
            throw new IamException("INVALID_DEVICE");
    }
}
