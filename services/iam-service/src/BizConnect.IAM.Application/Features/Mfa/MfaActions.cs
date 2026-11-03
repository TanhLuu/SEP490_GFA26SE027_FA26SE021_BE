using System.Security.Cryptography;
using System.Text.Json;
using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Application.Common;
using BizConnect.IAM.Application.Features.Authentication;
using BizConnect.IAM.Domain.Entities;
using BizConnect.IAM.Domain.Enums;

namespace BizConnect.IAM.Application.Features.Mfa;

/// <summary>MFA steps the enrollment, challenge, recovery and removal use cases share, all under the shared account lock.</summary>
/// <remarks>Factor activation, OTP consumption, recovery hashes, session promotion and security events must commit together.
/// Raw seeds/codes exist only for cryptography and one-time delivery; expected bad-code outcomes preserve lockout evidence.</remarks>
public sealed class MfaActions(IAccountLifecycleStore accounts, IAuthenticationStore authentication, IMfaStore store,
    IMfaRequirementEvaluator requirements, IMfaSecretProtector protector, ITotpService totp, IRecoveryCodeService recovery,
    IMfaChallengeTokens challenges, SessionTokenIssuer issuer, IPasswordHasher passwords, PasswordPolicyOptions passwordOptions,
    TotpOptions options, SessionOptions sessionOptions, TimeProvider clock)
{
    public sealed record Context(Account Account, AccountSecurityState State, Session Session, DateTimeOffset Now);
    private sealed record Outcome<T>(T? Value, IamException? Error);
    public static IamException Error(string code) => new(code, ErrorKind.Unauthorized);

    // All security workflows take the same account lock as login/refresh/password changes.
    // Expected bad-code evidence commits; unrelated errors roll back the entire transaction.
    public async Task<T> Run<T>(Guid accountId, Guid sessionId, MfaChallengeIdentity? challenge,
        Func<Context, CancellationToken, Task<T>> work, CancellationToken ct)
    {
        var outcome = await accounts.TransactionAsync(async cancel =>
        {
            var account = await accounts.LockAccountAsync(accountId, cancel);
            var credential = await accounts.CredentialAsync(accountId, cancel);
            var state = await accounts.SecurityAsync(accountId, cancel);
            var session = await authentication.SessionAsync(accountId, sessionId, cancel);
            var now = clock.GetUtcNow();
            if (credential is null || credential.MustChangePassword || account?.Status != AccountStatus.ACTIVE || account.EmailVerifiedAt is null || state is null || session is null ||
                session.RevokedAt is not null || session.IdleExpiresAt <= now || session.AbsoluteExpiresAt <= now)
                throw Error(challenge is null ? "UNAUTHORIZED" : "MFA_CHALLENGE_INVALID");
            if (session.DeviceId is { } deviceId)
            {
                var device = await authentication.DeviceAsync(accountId, deviceId, cancel);
                if (device is null || device.RevokedAt is not null) throw Error("UNAUTHORIZED");
            }
            if (challenge is not null && (challenge.SecurityStamp != state.SecurityStamp || session.MfaVerifiedAt is not null))
                throw Error("MFA_CHALLENGE_INVALID");
            try { return new Outcome<T>(await work(new(account, state, session, now), cancel), null); }
            catch (IamException ex) when (ex.Code is "MFA_INVALID_CODE" or "MFA_CODE_REPLAYED" or "MFA_RECOVERY_CODE_INVALID")
            {
                state.LastMfaFailureAt = state.UpdatedAt = now;
                return new Outcome<T>(default, ex);
            }
        }, ct);
        if (outcome.Error is not null) throw outcome.Error;
        return outcome.Value!;
    }

    public async Task<MfaSetupResult> Begin(Context context, CancellationToken ct)
    {
        await store.RevokePendingAsync(context.Account.AccountId, context.Now, ct);
        var id = Guid.NewGuid();
        var secret = totp.GenerateSecret();
        try
        {
            var encrypted = protector.Encrypt(id, context.Account.AccountId, secret);
            store.Add(new MfaFactor { FactorId = id, AccountId = context.Account.AccountId, FactorType = MfaFactorType.TOTP,
                SecretCiphertext = encrypted.Ciphertext, EncryptionKeyVersion = encrypted.KeyVersion,
                Status = MfaFactorStatus.PENDING, CreatedAt = context.Now });
            return totp.Setup(id, context.Account.Email, secret);
        }
        finally { CryptographicOperations.ZeroMemory(secret); }
    }

    /// <summary>Completes a login challenge with a TOTP code or, when useRecovery is set, a one-time recovery code.</summary>
    public Task<TokenPair> VerifyChallengeAsync(string token, string code, bool useRecovery, CancellationToken ct)
    {
        var challenge = challenges.Validate(token, "MFA_VERIFY");
        return Run(challenge.AccountId, challenge.SessionId, challenge, async (context, cancel) =>
        {
            var factor = await store.ActiveAsync(context.Account.AccountId, cancel) ?? throw Error("MFA_NOT_ENABLED");
            if (useRecovery)
            {
                var hash = recovery.Hash(code);
                if (hash is null || !await store.ConsumeRecoveryAsync(factor.FactorId, hash, context.Now, cancel)) throw Error("MFA_RECOVERY_CODE_INVALID");
            }
            else await Accept(factor, code, context.Now, cancel);
            var pair = await Promote(context, useRecovery ? "recovery" : "otp", cancel);
            Event(useRecovery ? "MfaRecoveryCodeUsed" : "AccountLoggedIn", context, factor.FactorId, useRecovery ? "recovery" : "otp");
            return pair;
        }, ct);
    }

    public async Task EnrollmentAllowed(Context context, CancellationToken ct)
    {
        if ((await requirements.EvaluateAsync(context.Account.AccountId, context.Now, ct)).Requirement != MfaRequirement.EnrollmentRequired)
            throw Error("MFA_CHALLENGE_INVALID");
    }
    public async Task<TokenPair> Promote(Context context, string method, CancellationToken ct)
    {
        var absolute = context.Now + sessionOptions.AbsoluteLifetime;
        var idle = context.Now + sessionOptions.IdleTimeout < absolute ? context.Now + sessionOptions.IdleTimeout : absolute;
        if (!await store.PromoteAsync(context.Account.AccountId, context.Session.SessionId, context.Now, idle, absolute, ct))
            throw Error("MFA_CHALLENGE_ALREADY_COMPLETED");
        context.Session.MfaVerifiedAt = context.Session.LastSeenAt = context.Now;
        context.Session.IdleExpiresAt = idle; context.Session.AbsoluteExpiresAt = absolute;
        context.State.LastSuccessfulLoginAt = context.State.UpdatedAt = context.Now;
        return issuer.Issue(context.Session, context.State, null, context.Now, method);
    }


    public async Task<MfaFactor> Pending(Context context, Guid factorId, CancellationToken ct)
    {
        var factor = await store.PendingAsync(context.Account.AccountId, factorId, ct);
        if (factor is null || factor.CreatedAt + options.SetupLifetime <= context.Now)
            throw new IamException("MFA_SETUP_NOT_FOUND", ErrorKind.NotFound);
        return factor;
    }
    public async Task Accept(MfaFactor factor, string code, DateTimeOffset now, CancellationToken ct)
    {
        var secret = protector.Decrypt(factor.FactorId, factor.AccountId, factor.SecretCiphertext, factor.EncryptionKeyVersion);
        DateTimeOffset? step;
        try { step = totp.Verify(secret, code, now); }
        finally { CryptographicOperations.ZeroMemory(secret); }
        if (step is null) throw Error("MFA_INVALID_CODE");
        if (!await store.AcceptStepAsync(factor.FactorId, factor.Status, step.Value, now, ct)) throw Error("MFA_CODE_REPLAYED");
    }
    public void Recent(Context context)
    {
        if (context.Session.MfaVerifiedAt is null || context.Session.MfaVerifiedAt < context.Now - options.RecentMfaLifetime)
            throw Error("MFA_REAUTHENTICATION_REQUIRED");
    }
    public async Task CheckPassword(Context context, string password, CancellationToken ct)
    {
        if (password is null || password.Length > passwordOptions.MaximumLength) throw Error("CURRENT_PASSWORD_INVALID");
        var credential = await accounts.CredentialAsync(context.Account.AccountId, ct);
        if (credential is null || passwords.Verify(credential.PasswordHash, password) == PasswordVerification.Failed) throw Error("CURRENT_PASSWORD_INVALID");
    }
    public IReadOnlyList<string> GenerateCodes(Guid factorId, DateTimeOffset now)
    {
        var codes = recovery.Generate();
        foreach (var code in codes) store.Add(new MfaRecoveryCode { RecoveryCodeId = Guid.NewGuid(), FactorId = factorId, CodeHash = code.Hash, CreatedAt = now });
        return codes.Select(x => x.RawToken).ToArray();
    }
    public void Event(string type, Context context, Guid factorId, string method)
    {
        var id = Guid.NewGuid();
        accounts.AddEvent(new OutboxMessage { EventId = id, EventType = type, AggregateType = "Account", AggregateId = context.Account.AccountId,
            PayloadVersion = 1, OccurredAt = context.Now, Status = OutboxMessageStatus.PENDING,
            Payload = JsonSerializer.SerializeToDocument(new { eventId = id, accountId = context.Account.AccountId, factorId,
                sessionId = context.Session.SessionId, occurredAt = context.Now, authenticationMethod = method, eventVersion = 1 }) });
    }
}
