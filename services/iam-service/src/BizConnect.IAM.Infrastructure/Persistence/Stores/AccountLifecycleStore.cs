using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Application.Common;
using BizConnect.IAM.Domain.Entities;
using BizConnect.IAM.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace BizConnect.IAM.Infrastructure.Persistence.Stores;

/// <summary>IAM-only transaction adapter; PostgreSQL constraints and account locks arbitrate concurrent lifecycle requests.</summary>
public sealed class AccountLifecycleStore(IAMDbContext db) : IAccountLifecycleStore
{
    public async Task<T> TransactionAsync<T>(Func<CancellationToken, Task<T>> work, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            var result = await work(cancellationToken);
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return result;
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException
            { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: "ux_account_email_lower" })
        {
            throw new IamException("EMAIL_ALREADY_REGISTERED", ErrorKind.Conflict);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new IamException("ACCOUNT_CONFLICT", ErrorKind.Conflict);
        }
        finally
        {
            // This store owns the use-case transaction; no stale entities survive a rollback.
            db.ChangeTracker.Clear();
        }
    }

    public Task<Account?> FindByEmailAsync(string email, CancellationToken ct)
        => db.Accounts.AsNoTracking().SingleOrDefaultAsync(x => x.Email.ToLower() == email, ct);
    public Task<Account?> FindAccountAsync(Guid accountId, CancellationToken ct)
        => db.Accounts.AsNoTracking().SingleOrDefaultAsync(x => x.AccountId == accountId, ct);

    public Task<bool> WasProvisionedAsAssociationAdministratorAsync(Guid accountId, CancellationToken ct)
        // Only evidence committed by the trusted Platform provisioning path identifies an AA.
        // An ordinary staff invitation must never be interpreted as ASSOCIATION_ADMIN.
        => db.InboxMessages.AsNoTracking().AnyAsync(x =>
            x.EventType == "platform.association-administrator-created.v1"
            && x.ProducerService == "platform-tenant-service" && x.PayloadVersion == 1
            && x.AggregateType == "Tenant" && x.Status == InboxMessageStatus.PROCESSED
            && x.Payload.RootElement.GetProperty("AccountId").GetString() == accountId.ToString(), ct);

    public async Task<Account?> LockAccountAsync(Guid accountId, CancellationToken ct)
    {
        // All account security workflows take this lock first. Subsequent statements use
        // READ COMMITTED snapshots after the lock, avoiding lost credential increments.
        var account = await db.Accounts.FromSqlInterpolated(
            $"SELECT * FROM account WHERE account_id = {accountId} FOR UPDATE").SingleOrDefaultAsync(ct);
        return account;
    }

    public Task<PasswordCredential?> CredentialAsync(Guid id, CancellationToken ct)
        => db.PasswordCredentials.SingleOrDefaultAsync(x => x.AccountId == id, ct);
    public Task<AccountSecurityState?> SecurityAsync(Guid id, CancellationToken ct)
        => db.AccountSecurityStates.SingleOrDefaultAsync(x => x.AccountId == id, ct);
    public Task<AccountActionToken?> FindTokenAsync(byte[] hash, AccountActionTokenPurpose purpose, CancellationToken ct)
        => db.AccountActionTokens.AsNoTracking().SingleOrDefaultAsync(x => x.TokenHash == hash && x.Purpose == purpose, ct);

    public async Task<bool> ConsumeAsync(byte[] hash, AccountActionTokenPurpose purpose, DateTimeOffset now, CancellationToken ct)
        // The predicate arbitrates single use at the database; a pre-read alone cannot prevent concurrent token replay.
        => await db.AccountActionTokens
            .Where(x => x.TokenHash == hash && x.Purpose == purpose && x.ConsumedAt == null &&
                x.InvalidatedAt == null && x.ExpiresAt > now)
            .ExecuteUpdateAsync(set => set.SetProperty(x => x.ConsumedAt, now), ct) == 1;

    public Task InvalidateAsync(Guid id, AccountActionTokenPurpose purpose, DateTimeOffset now, CancellationToken ct)
        => db.AccountActionTokens.Where(x => x.AccountId == id && x.Purpose == purpose &&
                x.ConsumedAt == null && x.InvalidatedAt == null && x.ExpiresAt > now)
            .ExecuteUpdateAsync(set => set.SetProperty(x => x.InvalidatedAt, now), ct);

    public async Task<bool> RecordFailedCodeAsync(Guid id, AccountActionTokenPurpose purpose, int limit, DateTimeOffset now, CancellationToken ct)
    {
        var live = db.AccountActionTokens.Where(x => x.AccountId == id && x.Purpose == purpose &&
            x.ConsumedAt == null && x.InvalidatedAt == null && x.ExpiresAt > now);
        await live.ExecuteUpdateAsync(set => set
            .SetProperty(x => x.FailedAttempts, x => x.FailedAttempts + 1)
            .SetProperty(x => x.InvalidatedAt, x => x.FailedAttempts + 1 >= limit ? now : (DateTimeOffset?)null), ct);
        return await db.AccountActionTokens.AnyAsync(x => x.AccountId == id && x.Purpose == purpose &&
            x.InvalidatedAt == now && x.FailedAttempts >= limit, ct);
    }

    public Task<bool> RecentlyIssuedAsync(Guid id, AccountActionTokenPurpose purpose, DateTimeOffset since, CancellationToken ct)
        => db.AccountActionTokens.AnyAsync(x => x.AccountId == id && x.Purpose == purpose && x.CreatedAt > since && x.InvalidatedAt == null && x.ConsumedAt == null, ct);

    public async Task RevokeSessionsAsync(Guid id, DateTimeOffset now, CancellationToken ct)
    {
        await db.Sessions.Where(x => x.AccountId == id && x.RevokedAt == null)
            .ExecuteUpdateAsync(set => set.SetProperty(x => x.RevokedAt, now), ct);
        // Include unrevoked descendants of already revoked sessions as defensive cleanup.
        await db.RefreshTokens.Where(x => x.RevokedAt == null &&
                db.Sessions.Any(s => s.SessionId == x.SessionId && s.AccountId == id))
            .ExecuteUpdateAsync(set => set.SetProperty(x => x.RevokedAt, now), ct);
    }

    public void AddRegistration(Account account, AccountSecurityState state, PasswordCredential credential)
        => db.AddRange(account, state, credential);
    public void AddToken(AccountActionToken token) => db.AccountActionTokens.Add(token);
    public void AddEvent(OutboxMessage message) => db.OutboxMessages.Add(message);
}
