using System.Text.Json;
using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Domain.Entities;
using BizConnect.IAM.Domain.Enums;
using BizConnect.IAM.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace BizConnect.IAM.Infrastructure.Persistence.Stores;

public sealed class ProvisioningStore(IAMDbContext db) : IProvisioningLedger, IProvisioningLookups
{
    private const string EffectsSavepoint = "provisioning_effects";
    private IDbContextTransaction? _transaction;

    public async Task<T> InLockAsync<T>(Func<CancellationToken, Task<T>> work, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        _transaction = transaction;
        try
        {
            await AuthorizationStore.LockAsync(db, ct);
            var result = await work(ct);
            await transaction.CommitAsync(ct);
            return result;
        }
        finally { _transaction = null; }
    }

    public async Task<T> WithSavepointAsync<T>(Func<CancellationToken, Task<T>> effects, Func<Exception, CancellationToken, Task> recordFailure,
        CancellationToken ct)
    {
        var transaction = _transaction ?? throw new InvalidOperationException("Savepoints need an open provisioning transaction.");
        await transaction.CreateSavepointAsync(EffectsSavepoint, ct);
        try { return await effects(ct); }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (Exception failure)
        {
            // Preserve failed identity evidence while rolling back ALL grant/outbox effects.
            await transaction.RollbackToSavepointAsync(EffectsSavepoint, ct);
            db.ChangeTracker.Clear();
            await recordFailure(failure, ct);
            await db.SaveChangesAsync(ct); await transaction.CommitAsync(ct);
            throw;
        }
    }

    public Task<InboxMessage?> InboxAsync(Guid eventId, CancellationToken ct) =>
        db.InboxMessages.SingleOrDefaultAsync(x => x.EventId == eventId, ct);

    public async Task<IReadOnlyList<InboxMessage>> ProcessedForAggregateAsync(string eventType, Guid aggregateId, CancellationToken ct) =>
        await Processed(eventType).Where(x => x.AggregateId == aggregateId).ToArrayAsync(ct);

    // Provisioning commands are stored with web JSON names, so the account is payload.accountId.
    public async Task<IReadOnlyList<InboxMessage>> ProcessedForAccountAsync(string eventType, Guid accountId, CancellationToken ct) =>
        await Processed(eventType).Where(x => EF.Functions.JsonContains(x.Payload, JsonSerializer.Serialize(new { accountId }, (JsonSerializerOptions?)null))).ToArrayAsync(ct);

    // Read through ix_inbox_message_processed_type_aggregate (event_type, aggregate_id) WHERE status = PROCESSED.
    private IQueryable<InboxMessage> Processed(string eventType) =>
        db.InboxMessages.AsNoTracking().Where(x => x.EventType == eventType && x.Status == InboxMessageStatus.PROCESSED);

    public void AddInbox(InboxMessage message) => db.InboxMessages.Add(message);

    public Task SaveAsync(CancellationToken ct) => db.SaveChangesAsync(ct);

    public Task<bool> EmailTakenAsync(string normalizedEmail, Guid? exceptAccountId, CancellationToken ct) =>
        db.Accounts.AnyAsync(a => a.AccountId != exceptAccountId && a.Email.ToLower() == normalizedEmail, ct);

    public Task<bool> HoldsSuperAdminAsync(Guid accountId, CancellationToken ct) =>
        (from grant in db.AccountRoleAssignments join role in db.Roles on grant.RoleId equals role.RoleId
         where grant.AccountId == accountId && grant.Status == RoleAssignmentStatus.ACTIVE && grant.RevokedAt == null
             && role.RoleType == RoleType.SYSTEM && role.Code == "SUPER_ADMIN"
         select grant).AnyAsync(ct);

    public Task<bool> IsEffectivePlatformSuperAdminAsync(Guid accountId, DateTimeOffset now, CancellationToken ct) =>
        (from assignment in db.AccountRoleAssignments join role in db.Roles on assignment.RoleId equals role.RoleId
         where assignment.AccountId == accountId && assignment.Status == RoleAssignmentStatus.ACTIVE && assignment.RevokedAt == null
             && assignment.EffectiveFrom <= now && (assignment.ExpiresAt == null || assignment.ExpiresAt > now)
             && assignment.TargetScopeType == ScopeType.PLATFORM && assignment.TargetScopeId == null
             && role.RoleType == RoleType.SYSTEM && role.Code == "SUPER_ADMIN" && role.Status == RoleStatus.ACTIVE
             && role.OwnerScopeType == OwnerScopeType.PLATFORM && role.OwnerScopeId == null
         select assignment).AnyAsync(ct);

    public Task<bool> HasActiveAssignmentAsync(Guid accountId, DateTimeOffset now, CancellationToken ct) =>
        db.AccountRoleAssignments.AnyAsync(x => x.AccountId == accountId
            && x.Status == RoleAssignmentStatus.ACTIVE && (x.ExpiresAt == null || x.ExpiresAt > now), ct);

    public Task<AccountRoleAssignment?> ActiveCompanyOwnerAsync(Guid accountId, Guid companyId, DateTimeOffset now, CancellationToken ct) =>
        (from a in db.AccountRoleAssignments
         join r in db.Roles on a.RoleId equals r.RoleId
         where a.AccountId == accountId && a.TargetScopeType == ScopeType.COMPANY
            && a.TargetScopeId == companyId && a.Status == RoleAssignmentStatus.ACTIVE && a.RevokedAt == null
            && a.EffectiveFrom <= now && (a.ExpiresAt == null || a.ExpiresAt > now)
            && r.Code == "BUSINESS_OWNER" && r.RoleType == RoleType.SYSTEM && r.Status == RoleStatus.ACTIVE
            && r.OwnerScopeType == OwnerScopeType.PLATFORM && r.OwnerScopeId == null
         select a).SingleOrDefaultAsync(ct);

    public Task<AccountRoleAssignment?> ActiveAssociationAdminAsync(Guid accountId, Guid tenantId, DateTimeOffset now, CancellationToken ct) =>
        (from assignment in db.AccountRoleAssignments
         join role in db.Roles on assignment.RoleId equals role.RoleId
         where assignment.AccountId == accountId && assignment.TargetScopeType == ScopeType.TENANT
            && assignment.TargetScopeId == tenantId && assignment.Status == RoleAssignmentStatus.ACTIVE
            && (assignment.ExpiresAt == null || assignment.ExpiresAt > now)
            && role.Code == "ASSOCIATION_ADMIN" && role.RoleType == RoleType.SYSTEM
            && role.OwnerScopeType == OwnerScopeType.PLATFORM && role.OwnerScopeId == null
         select assignment).SingleOrDefaultAsync(ct);

    public Task RevokeMfaFactorsAsync(Guid accountId, DateTimeOffset now, CancellationToken ct) =>
        db.MfaFactors.Where(f => f.AccountId == accountId && f.Status != MfaFactorStatus.REVOKED)
            .ExecuteUpdateAsync(set => set.SetProperty(f => f.Status, MfaFactorStatus.REVOKED).SetProperty(f => f.RevokedAt, now), ct);
}
