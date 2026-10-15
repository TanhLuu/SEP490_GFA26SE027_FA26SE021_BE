using System.Text.Json;
using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Application.Common;
using BizConnect.IAM.Domain.Entities;
using BizConnect.IAM.Domain.Enums;

namespace BizConnect.IAM.Application.Features.Accounts;

/// <summary>Owns account registration, verification, profile and password transitions within local IAM transactions.</summary>
/// <remarks>Registration persists account/credential/security state/token hash/event atomically. Verification consumes its
/// token with the status transition. Reset/change commits the new hash, stamp rotation and all session revocations together.
/// Secret delivery happens after commit and never uses the integration Outbox.</remarks>
public sealed class AccountLifecycleService(
    IAccountLifecycleStore store, IPasswordHasher passwords, ISecureTokenService tokens,
    IAccountActionMessageSender sender, PasswordPolicy policy,
    AccountActionTokenOptions options, TimeProvider time)
{
    public async Task<RegisteredAccount> RegisterAsync(RegisterRequest request, CancellationToken ct = default)
    {
        var email = AccountValidation.Email(request.Email);
        var profile = AccountValidation.Profile(request.DisplayName, request.Phone);
        policy.Validate(request.Password);
        if (await store.FindByEmailAsync(email, ct) is not null)
            throw new IamException("EMAIL_ALREADY_REGISTERED", ErrorKind.Conflict);
        var hash = passwords.HashPassword(request.Password);
        var token = tokens.Generate();
        var now = time.GetUtcNow();
        var account = new Account
        {
            AccountId = Guid.NewGuid(), Email = email, DisplayName = profile.DisplayName, Phone = profile.Phone,
            Status = AccountStatus.PENDING_VERIFICATION, CreationSource = AccountCreationSource.SELF_REGISTRATION,
            CreatedAt = now, UpdatedAt = now, StatusChangedAt = now
        };
        var result = await store.TransactionAsync(async cancel =>
        {
            // A friendly precheck; the PostgreSQL unique expression index remains authoritative.
            if (await store.FindByEmailAsync(email, cancel) is not null)
                throw new IamException("EMAIL_ALREADY_REGISTERED", ErrorKind.Conflict);
            store.AddRegistration(account,
                new AccountSecurityState { AccountId = account.AccountId, SecurityStamp = Guid.NewGuid(), UpdatedAt = now },
                new PasswordCredential
                {
                    AccountId = account.AccountId, PasswordHash = hash, Algorithm = passwords.Algorithm,
                    PasswordChangedAt = now, CredentialVersion = 1, MustChangePassword = false
                });
            AddToken(account.AccountId, AccountActionTokenPurpose.EMAIL_VERIFICATION, token.Hash, now);
            Event("AccountRegistered", account.AccountId, now);
            return new RegisteredAccount(account.AccountId, account.Email, account.DisplayName, account.Status.Canonical().ToString());
        }, ct);
        await DeliverAsync(account, AccountActionTokenPurpose.EMAIL_VERIFICATION, token.RawToken, now + options.EmailVerificationLifetime, ct);
        return result;
    }

    public Task VerifyEmailAsync(string rawToken, CancellationToken ct = default)
    {
        AccountValidation.Token(rawToken);
        var hash = tokens.Hash(rawToken);
        return store.TransactionAsync(async cancel =>
        {
            var token = await store.FindTokenAsync(hash, AccountActionTokenPurpose.EMAIL_VERIFICATION, cancel)
                ?? throw new IamException("INVALID_ACTION_TOKEN");
            var account = await store.LockAccountAsync(token.AccountId, cancel);
            var now = time.GetUtcNow();
            if (account is null || account.Status != AccountStatus.PENDING_VERIFICATION ||
                account.EmailVerifiedAt is not null)
                throw new IamException("INVALID_ACTION_TOKEN");
            if (!await store.ConsumeAsync(hash, AccountActionTokenPurpose.EMAIL_VERIFICATION, now, cancel))
                throw new IamException("INVALID_ACTION_TOKEN");
            account.EmailVerifiedAt = now;
            account.Status = AccountStatus.ACTIVE;
            account.StatusChangedAt = account.UpdatedAt = now;
            Event("AccountEmailVerified", account.AccountId, now);
            return true;
        }, ct);
    }

    public Task ResendVerificationAsync(string email, CancellationToken ct = default)
        => RequestActionAsync(email, AccountActionTokenPurpose.EMAIL_VERIFICATION, ct);

    public Task ForgotPasswordAsync(string email, CancellationToken ct = default)
        => RequestActionAsync(email, AccountActionTokenPurpose.PASSWORD_RESET, ct);

    private async Task RequestActionAsync(string input, AccountActionTokenPurpose purpose, CancellationToken ct)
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
            var token = tokens.Generate();
            AddToken(found.AccountId, purpose, token.Hash, now);
            if (purpose == AccountActionTokenPurpose.PASSWORD_RESET) Event("PasswordResetRequested", found.AccountId, now);
            return (account!, token, now + (purpose == AccountActionTokenPurpose.EMAIL_VERIFICATION ? options.EmailVerificationLifetime : options.PasswordResetLifetime));
        }, ct);
        if (delivery is { } message)
            await DeliverAsync(message.Account, purpose, message.Token.RawToken, message.ExpiresAt, ct);
    }

    public Task ResetPasswordAsync(ResetPasswordRequest request, CancellationToken ct = default)
    {
        AccountValidation.Token(request.Token);
        policy.Validate(request.NewPassword);
        var hash = tokens.Hash(request.Token);
        return store.TransactionAsync(async cancel =>
        {
            var token = await store.FindTokenAsync(hash, AccountActionTokenPurpose.PASSWORD_RESET, cancel)
                ?? throw new IamException("INVALID_ACTION_TOKEN");
            var account = await store.LockAccountAsync(token.AccountId, cancel);
            var now = time.GetUtcNow();
            if (account is null || !CanChangeCredential(account) || account.EmailVerifiedAt is null)
                throw new IamException("INVALID_ACTION_TOKEN");
            if (!await store.ConsumeAsync(hash, AccountActionTokenPurpose.PASSWORD_RESET, now, cancel))
                throw new IamException("INVALID_ACTION_TOKEN");
            await ReplacePasswordAsync(account, request.NewPassword, "PASSWORD_RESET", "PasswordResetCompleted", now, cancel);
            return true;
        }, ct);
    }

    // The controller supplies accountId from the validated current-account context, never from the request body.
    public Task ChangePasswordAsync(Guid accountId, ChangePasswordRequest request, CancellationToken ct = default)
    {
        policy.ValidateVerificationInput(request.CurrentPassword);
        policy.Validate(request.NewPassword);
        return store.TransactionAsync(async cancel =>
        {
            var account = await store.LockAccountAsync(accountId, cancel)
                ?? throw new IamException("ACCOUNT_NOT_FOUND", ErrorKind.NotFound);
            if (!CanChangeCredential(account)) throw new IamException("ACCOUNT_NOT_ELIGIBLE");
            var credential = await store.CredentialAsync(accountId, cancel)
                ?? throw new IamException("CURRENT_PASSWORD_INVALID");
            if (passwords.Verify(credential.PasswordHash, request.CurrentPassword) == PasswordVerification.Failed)
                throw new IamException("CURRENT_PASSWORD_INVALID");
            if (passwords.Verify(credential.PasswordHash, request.NewPassword) != PasswordVerification.Failed)
                throw new IamException("PASSWORD_UNCHANGED");
            await ReplacePasswordAsync(account, request.NewPassword, "PASSWORD_CHANGED", "PasswordChanged", time.GetUtcNow(), cancel);
            return true;
        }, ct);
    }

    internal Task CompleteInitialPasswordAsync(Account account, string password, DateTimeOffset now, CancellationToken ct)
        => ReplacePasswordAsync(account, password, "INITIAL_PASSWORD_CHANGED", "PasswordChanged", now, ct);

    private async Task ReplacePasswordAsync(Account account, string password, string reason, string eventType,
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
        await store.RevokeSessionsAsync(account.AccountId, reason, now, ct);
        Event(eventType, account.AccountId, now);
    }

    public async Task<AccountProfile> GetMyProfileAsync(Guid accountId, CancellationToken ct = default)
        => await ProfileAsync(await store.FindAccountAsync(accountId, ct)
            ?? throw new IamException("ACCOUNT_NOT_FOUND", ErrorKind.NotFound), ct);

    public Task<AccountProfile> UpdateMyProfileAsync(Guid accountId, UpdateProfileRequest request, CancellationToken ct = default)
    {
        var fields = AccountValidation.Profile(request.DisplayName, request.Phone);
        return store.TransactionAsync(async cancel =>
        {
            var account = await store.LockAccountAsync(accountId, cancel)
                ?? throw new IamException("ACCOUNT_NOT_FOUND", ErrorKind.NotFound);
            if (account.Status.Canonical() is AccountStatus.SUSPENDED or AccountStatus.DEACTIVATED)
                throw new IamException("ACCOUNT_NOT_ELIGIBLE");
            account.DisplayName = fields.DisplayName;
            account.Phone = fields.Phone;
            account.UpdatedAt = time.GetUtcNow();
            return await ProfileAsync(account, cancel);
        }, ct);
    }

    private void AddToken(Guid accountId, AccountActionTokenPurpose purpose, byte[] hash, DateTimeOffset now)
        => store.AddToken(new AccountActionToken
        {
            TokenId = Guid.NewGuid(), AccountId = accountId, Purpose = purpose, TokenHash = hash, CreatedAt = now,
            ExpiresAt = now + (purpose == AccountActionTokenPurpose.EMAIL_VERIFICATION
                ? options.EmailVerificationLifetime : options.PasswordResetLifetime)
        });

    private void Event(string type, Guid accountId, DateTimeOffset now)
    {
        var id = Guid.NewGuid();
        store.AddEvent(new OutboxMessage
        {
            EventId = id, EventType = type, AggregateType = "Account", AggregateId = accountId,
            PayloadVersion = 1, Payload = JsonSerializer.SerializeToDocument(new { eventId = id, accountId, occurredAt = now, eventVersion = 1 }),
            OccurredAt = now, Status = OutboxMessageStatus.PENDING
        });
    }

    private async Task DeliverAsync(Account account, AccountActionTokenPurpose purpose, string token, DateTimeOffset expiresAt, CancellationToken ct)
    {
        try { await sender.SendAsync(account.AccountId, account.Email, account.DisplayName, purpose, token, expiresAt, ct); }
        catch (Exception)
        {
            // Best effort, after commit. Never log provider exceptions: they can contain token URLs.
            // Resend/forgot-password permits recovery after cooldown. No secret is queued for retry.
        }
    }

    private static bool CanChangeCredential(Account account) => account.Status == AccountStatus.ACTIVE;
    private async Task<AccountProfile> ProfileAsync(Account account, CancellationToken ct)
    {
        // Account identity is available before approval/payment. This is never an authorization grant:
        // scoped effective permissions still require Company approval or paid Tenant activation.
        var onboardingRole = account.CreationSource == AccountCreationSource.SELF_REGISTRATION
            ? "BUSINESS_OWNER"
            : account.CreationSource == AccountCreationSource.INVITATION
                && await store.WasProvisionedAsAssociationAdministratorAsync(account.AccountId, ct)
                ? "ASSOCIATION_ADMIN" : null;
        return new(account.AccountId, account.Email, account.DisplayName,
            account.Phone, account.Status.Canonical().ToString(), account.EmailVerifiedAt,
            account.CreatedAt, account.UpdatedAt, onboardingRole);
    }
}
