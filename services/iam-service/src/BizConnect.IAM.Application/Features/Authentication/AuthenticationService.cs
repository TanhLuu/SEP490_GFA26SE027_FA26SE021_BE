using System.Net;
using System.Text.Json;
using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Application.Common;
using BizConnect.IAM.Domain.Entities;
using BizConnect.IAM.Domain.Enums;
using BizConnect.IAM.Application.Features.Mfa;

namespace BizConnect.IAM.Application.Features.Authentication;

/// <summary>Account-serialized login, refresh and revocation workflows; credentials never enter persisted event payloads.</summary>
/// <remarks>Login commits failure counters even when returning a denial. Successful login commits session/refresh hash/event
/// together. Refresh atomically consumes the parent and issues one child; detected reuse revokes the session and descendants.</remarks>
public sealed class AuthenticationService(IAccountLifecycleStore accounts, IAuthenticationStore store,
    IPasswordHasher passwords, IDummyPasswordVerifier dummy, ISecureTokenService tokens,
    SessionTokenIssuer issuer, LoginSecurityPolicy security, SessionOptions sessions,
    IMfaRequirementEvaluator mfa, IMfaChallengeTokens challenges, TotpOptions totp,
    PasswordPolicyOptions passwordOptions, TimeProvider clock)
{
    private sealed record Outcome(LoginResult? Pair, IamException? Error);
    private static IamException InvalidLogin() => new("INVALID_CREDENTIALS", ErrorKind.Unauthorized);
    private static IamException InvalidRefresh() => new("INVALID_REFRESH_TOKEN", ErrorKind.Unauthorized);

    public async Task<LoginResult> LoginAsync(LoginRequest request, IPAddress? ip, CancellationToken ct = default)
    {
        if (request.Password is null || request.Password.Length > passwordOptions.MaximumLength) throw InvalidLogin();
        string email;
        try { email = AccountValidation.Email(request.Email); }
        catch (IamException) { dummy.Verify(request.Password); throw InvalidLogin(); }
        ValidateDevice(request.Device);
        var found = await accounts.FindByEmailAsync(email, ct);
        if (found is null) { dummy.Verify(request.Password); throw InvalidLogin(); }
        var outcome = await accounts.TransactionAsync(async cancel =>
        {
            var account = await accounts.LockAccountAsync(found.AccountId, cancel);
            if (account is null) { dummy.Verify(request.Password); return new Outcome(null, InvalidLogin()); }
            var credential = await accounts.CredentialAsync(account.AccountId, cancel);
            var state = await accounts.SecurityAsync(account.AccountId, cancel);
            if (credential is null || state is null) { dummy.Verify(request.Password); return new Outcome(null, InvalidLogin()); }
            var verified = passwords.Verify(credential.PasswordHash, request.Password);
            var now = clock.GetUtcNow();
            if (verified == PasswordVerification.Failed)
            {
                if (security.Fail(state, now)) Event("AccountTemporarilyLocked", account.AccountId, null, null, "FAILED_LOGIN_THRESHOLD", now);
                // Return an outcome, not an exception: failed-attempt state must commit.
                return new Outcome(null, InvalidLogin());
            }
            var statusError = account.Status.Canonical() switch
            {
                AccountStatus.PENDING_VERIFICATION => "EMAIL_VERIFICATION_REQUIRED",
                AccountStatus.SUSPENDED => "ACCOUNT_SUSPENDED",
                AccountStatus.DEACTIVATED => "ACCOUNT_DEACTIVATED",
                _ => account.EmailVerifiedAt is null ? "EMAIL_VERIFICATION_REQUIRED" : null
            };
            if (statusError is not null) return new Outcome(null, new IamException(statusError, ErrorKind.Forbidden));
            if (security.IsLocked(state, now)) return new Outcome(null, new IamException("ACCOUNT_TEMPORARILY_LOCKED", ErrorKind.Locked));
            Device? device = null;
            if (!string.IsNullOrEmpty(request.Device?.Identifier))
            {
                var hash = tokens.Hash(request.Device.Identifier);
                device = await store.DeviceAsync(account.AccountId, hash, cancel);
                if (device?.RevokedAt is not null) return new Outcome(null, new IamException("DEVICE_REVOKED", ErrorKind.Forbidden));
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
            AbsoluteExpiresAt = absolute, IdleExpiresAt = Min(now + sessions.IdleTimeout, absolute) };
        store.Add(session);
        var pair = IssuePair(session, state, null, now);
        Event("AccountLoggedIn", account.AccountId, session.SessionId, device?.DeviceId, "PASSWORD", now);
        return pair;
    }

    private TokenPair IssuePair(Session session, AccountSecurityState state, Guid? parent, DateTimeOffset now)
        => issuer.Issue(session, state, parent, now);

    public async Task<TokenPair> RefreshAsync(string raw, CancellationToken ct = default)
    {
        try { AccountValidation.Token(raw); } catch (IamException) { throw InvalidRefresh(); }
        var hash = tokens.Hash(raw);
        var owner = await store.RefreshOwnerAsync(hash, ct);
        if (owner is null) throw InvalidRefresh();
        var outcome = await accounts.TransactionAsync(async cancel =>
        {
            var account = await accounts.LockAccountAsync(owner.Value, cancel);
            // Re-read token/session AFTER the common account lock. Never use a stale tracked lookup.
            var token = await store.RefreshAsync(hash, cancel);
            if (account is null || token is null) return new Outcome(null, InvalidRefresh());
            var session = await store.SessionAsync(owner.Value, token.SessionId, cancel);
            var now = clock.GetUtcNow();
            if (session is null) return new Outcome(null, InvalidRefresh());
            if (token.ConsumedAt is not null)
            {
                // Strict reuse policy includes accidental concurrent client refreshes: do not resurrect or return the old child.
                // The denial is returned after committing revocation and reuse evidence, not thrown inside the transaction.
                if (token.ReuseDetectedAt is null)
                {
                    token.ReuseDetectedAt = now;
                    Event("RefreshTokenReuseDetected", owner.Value, session.SessionId, session.DeviceId, "REFRESH_TOKEN_REUSE", now);
                }
                await store.RevokeAsync(owner.Value, session.SessionId, null, "REFRESH_TOKEN_REUSE", now, cancel);
                return new Outcome(null, InvalidRefresh());
            }
            var credential = await accounts.CredentialAsync(owner.Value, cancel);
            var state = await accounts.SecurityAsync(owner.Value, cancel);
            var device = session.DeviceId is { } id ? await store.DeviceAsync(owner.Value, id, cancel) : null;
            if (credential is null || credential.MustChangePassword || state is null || account.Status != AccountStatus.ACTIVE || account.EmailVerifiedAt is null ||
                token.RevokedAt is not null || token.ExpiresAt <= now || session.RevokedAt is not null ||
                session.IdleExpiresAt <= now || session.AbsoluteExpiresAt <= now ||
                (session.DeviceId is not null && (device is null || device.RevokedAt is not null)))
                return new Outcome(null, InvalidRefresh());
            if (!await store.ConsumeAsync(token.RefreshTokenId, now, cancel)) return new Outcome(null, InvalidRefresh());
            if (now - session.LastSeenAt >= sessions.ActivityUpdateInterval)
            {
                session.LastSeenAt = now;
                if (device is not null && device.LastSeenAt < now) device.LastSeenAt = now;
                session.IdleExpiresAt = Min(now + sessions.IdleTimeout, session.AbsoluteExpiresAt);
            }
            return new Outcome(IssuePair(session, state, token.RefreshTokenId, now), null);
        }, ct);
        return (TokenPair?)outcome.Pair ?? throw outcome.Error!;
    }

    public Task<IReadOnlyList<SessionView>> SessionsAsync(Guid accountId, Guid currentSession, CancellationToken ct = default, int page = 1, int pageSize = 20)
    {
        BizConnect.IAM.Application.Features.Authorization.ScopeRules.Pagination(page, pageSize);
        return store.SessionsAsync(accountId, currentSession, ct, page, pageSize);
    }
    public Task<IReadOnlyList<DeviceView>> DevicesAsync(Guid accountId, CancellationToken ct = default, int page = 1, int pageSize = 20)
    {
        BizConnect.IAM.Application.Features.Authorization.ScopeRules.Pagination(page, pageSize);
        return store.DevicesAsync(accountId, ct, page, pageSize);
    }
    public Task LogoutAsync(Guid accountId, Guid sessionId, CancellationToken ct = default)
        => RevokeAsync(accountId, sessionId, null, "LOGOUT", ct);
    public Task LogoutAllAsync(Guid accountId, CancellationToken ct = default)
        => RevokeAsync(accountId, null, null, "LOGOUT_ALL", ct);
    public Task RevokeSessionAsync(Guid accountId, Guid sessionId, CancellationToken ct = default)
        => RevokeAsync(accountId, sessionId, null, "USER_REVOKED_SESSION", ct);
    public Task RevokeDeviceAsync(Guid accountId, Guid deviceId, CancellationToken ct = default)
        => RevokeAsync(accountId, null, deviceId, "DEVICE_REVOKED", ct);

    private Task RevokeAsync(Guid accountId, Guid? sessionId, Guid? deviceId, string reason, CancellationToken ct)
        => accounts.TransactionAsync(async cancel =>
        {
            if (await accounts.LockAccountAsync(accountId, cancel) is null) throw new IamException("RESOURCE_NOT_FOUND", ErrorKind.NotFound);
            var now = clock.GetUtcNow();
            if (sessionId is { } sid)
            {
                var session = await store.SessionAsync(accountId, sid, cancel) ?? throw new IamException("RESOURCE_NOT_FOUND", ErrorKind.NotFound);
                if (session.RevokedAt is not null) return true;
            }
            if (deviceId is { } did)
            {
                var device = await store.DeviceAsync(accountId, did, cancel) ?? throw new IamException("RESOURCE_NOT_FOUND", ErrorKind.NotFound);
                if (device.RevokedAt is not null) return true;
                device.RevokedAt = now;
            }
            await store.RevokeAsync(accountId, sessionId, deviceId, reason, now, cancel);
            Event(deviceId is not null ? "DeviceRevoked" : sessionId is null ? "AllSessionsRevoked" : "SessionRevoked",
                accountId, sessionId, deviceId, reason, now);
            return true;
        }, ct);

    private void Event(string type, Guid accountId, Guid? sessionId, Guid? deviceId, string reason, DateTimeOffset now)
    {
        var id = Guid.NewGuid();
        accounts.AddEvent(new OutboxMessage { EventId = id, EventType = type, AggregateType = "Account",
            AggregateId = accountId, PayloadVersion = 1, OccurredAt = now, Status = OutboxMessageStatus.PENDING,
            Payload = JsonSerializer.SerializeToDocument(new { eventId = id, accountId, sessionId, deviceId, reason, occurredAt = now, eventVersion = 1 }) });
    }
    private static DateTimeOffset Min(DateTimeOffset a, DateTimeOffset b) => a < b ? a : b;
    private static void ValidateDevice(LoginDevice? device)
    {
        if (device is null) return;
        if (device.Identifier?.Length > 512 || device.Name?.Length > 150 || device.Platform?.Length > 50 || device.Browser?.Length > 80)
            throw new IamException("INVALID_DEVICE");
    }
}
