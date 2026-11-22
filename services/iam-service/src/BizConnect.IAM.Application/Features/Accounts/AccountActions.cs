using System.Security.Cryptography;
using System.Text.Json;
using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Application.Common;
using BizConnect.IAM.Domain.Entities;
using BizConnect.IAM.Domain.Enums;

namespace BizConnect.IAM.Application.Features.Accounts;

/// <summary>Steps the account use cases share: action tokens, outbox events, password replacement and secret delivery.</summary>
/// <remarks>Registration persists account/credential/security state/token hash/event atomically. Verification consumes its
/// token with the status transition. Reset/change commits the new hash, stamp rotation and all session revocations together.
/// Secret delivery happens after commit and never uses the integration Outbox.</remarks>
public sealed class AccountActions(
    IAccountLifecycleStore store, IPasswordHasher passwords, ISecureTokenService tokens,
    IAccountActionMessageSender sender, AccountActionTokenOptions options, TimeProvider time)
{
    public static bool CanChangeCredential(Account account) => account.Status == AccountStatus.ACTIVE;

    /// <summary>Issues a verification or reset link. Unknown, ineligible or recently served addresses get the same silent result.</summary>
    public async Task RequestAsync(string input, AccountActionTokenPurpose purpose, CancellationToken ct)
    {
        string email;
        try { email = AccountValidation.Email(input); }
        catch (IamException) { return; }
        var found = await store.FindByEmailAsync(email, ct);
        if (found is null) return;
        // Raw token lives in this operation only and is delivered after commit.
        var delivery = await store.TransactionAsync(async cancel =>
        {
            var account = await store.LockAccountAsync(found.AccountId, cancel);
            var now = time.GetUtcNow();
            var eligible = account is not null && (purpose == AccountActionTokenPurpose.EMAIL_VERIFICATION
                ? account.Status == AccountStatus.PENDING_VERIFICATION && account.EmailVerifiedAt is null
                : CanChangeCredential(account) && account.EmailVerifiedAt is not null);
            if (!eligible || await store.RecentlyIssuedAsync(found.AccountId, purpose, now - options.RequestCooldown, cancel))
                return ((Account Account, GeneratedToken Token, DateTimeOffset ExpiresAt)?)null;
            await store.InvalidateAsync(found.AccountId, purpose, now, cancel);
            // Verification and password reset both email a 6-digit code.
            var token = purpose is AccountActionTokenPurpose.EMAIL_VERIFICATION or AccountActionTokenPurpose.PASSWORD_RESET
                ? VerificationCode(found.AccountId)
                : tokens.Generate();
            AddToken(found.AccountId, purpose, token.Hash, now);
            if (purpose == AccountActionTokenPurpose.PASSWORD_RESET) Event("PasswordResetRequested", found.AccountId, now);
            return (account!, token, now + Lifetime(purpose));
        }, ct);
        if (delivery is { } message)
            await DeliverAsync(message.Account, purpose, message.Token.RawToken, message.ExpiresAt, ct);
    }

    /// <summary>Stores the new hash, rotates the security stamp and revokes every session in the caller's transaction.</summary>
    public async Task ReplacePasswordAsync(Account account, string password, string eventType,
        DateTimeOffset now, CancellationToken ct)
    {
        var credential = await store.CredentialAsync(account.AccountId, ct)
            ?? throw new IamException("ACCOUNT_NOT_ELIGIBLE");
        var state = await store.SecurityAsync(account.AccountId, ct)
            ?? throw new IamException("ACCOUNT_NOT_ELIGIBLE");
        credential.PasswordHash = passwords.HashPassword(password);
        credential.Algorithm = passwords.Algorithm;
        credential.PasswordChangedAt = now;
        credential.CredentialVersion = checked(credential.CredentialVersion + 1);
        credential.MustChangePassword = false;
        state.SecurityStamp = Guid.NewGuid();
        state.UpdatedAt = account.UpdatedAt = now;
        await store.InvalidateAsync(account.AccountId, AccountActionTokenPurpose.PASSWORD_RESET, now, ct);
        await store.RevokeSessionsAsync(account.AccountId, now, ct);
        Event(eventType, account.AccountId, now);
    }

    /// <summary>Wrong codes allowed per emailed verification code before it stops working.</summary>
    public const int VerificationCodeAttempts = 5;

    /// <summary>A 6-digit email code (verification, password reset); its hash includes the account so equal codes never collide.</summary>
    public GeneratedToken VerificationCode(Guid accountId)
    {
        var code = RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6");
        return new GeneratedToken(code, VerificationHash(accountId, code));
    }

    public byte[] VerificationHash(Guid accountId, string code) => tokens.Hash($"{accountId:N}:{code}");

    public TimeSpan Lifetime(AccountActionTokenPurpose purpose) => purpose == AccountActionTokenPurpose.EMAIL_VERIFICATION
        ? options.EmailVerificationLifetime : options.PasswordResetLifetime;

    public void AddToken(Guid accountId, AccountActionTokenPurpose purpose, byte[] hash, DateTimeOffset now)
        => store.AddToken(new AccountActionToken
        {
            TokenId = Guid.NewGuid(), AccountId = accountId, Purpose = purpose, TokenHash = hash, CreatedAt = now,
            ExpiresAt = now + Lifetime(purpose)
        });

    public void Event(string type, Guid accountId, DateTimeOffset now)
    {
        var id = Guid.NewGuid();
        store.AddEvent(new OutboxMessage
        {
            EventId = id, EventType = type, AggregateType = "Account", AggregateId = accountId,
            PayloadVersion = 1, Payload = JsonSerializer.SerializeToDocument(new { eventId = id, accountId, occurredAt = now, eventVersion = 1 }),
            OccurredAt = now
        });
    }

    public async Task DeliverAsync(Account account, AccountActionTokenPurpose purpose, string token, DateTimeOffset expiresAt, CancellationToken ct)
    {
        try { await sender.SendAsync(account.AccountId, account.Email, account.DisplayName, purpose, token, expiresAt, ct); }
        catch (Exception)
        {
            // Best effort, after commit. Never log provider exceptions: they can contain token URLs.
            // Resend/forgot-password permits recovery after cooldown. No secret is queued for retry.
        }
    }

    public async Task<AccountProfile> ProfileAsync(Account account, CancellationToken ct)
    {
        // Account identity is available before approval/payment. This is never an authorization grant:
        // scoped effective permissions still require Company approval or paid Tenant activation.
        var onboardingRole = account.CreationSource == AccountCreationSource.SELF_REGISTRATION
            ? "BUSINESS_OWNER"
            : account.CreationSource == AccountCreationSource.INVITATION
                && await store.WasProvisionedAsAssociationAdministratorAsync(account.AccountId, ct)
                ? "ASSOCIATION_ADMIN" : null;
        return new(account.AccountId, account.Email, account.DisplayName,
            account.Phone, account.Status.ToString(), account.EmailVerifiedAt,
            account.CreatedAt, account.UpdatedAt, onboardingRole);
    }
}
