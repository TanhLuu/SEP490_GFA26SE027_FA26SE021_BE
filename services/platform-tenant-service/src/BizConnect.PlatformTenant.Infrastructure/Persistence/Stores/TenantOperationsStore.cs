using Microsoft.EntityFrameworkCore;
using BizConnect.PlatformTenant.Application.Common;

using BizConnect.PlatformTenant.Application.Features.TenantOperations;
using BizConnect.PlatformTenant.Domain.Entities;

namespace BizConnect.PlatformTenant.Infrastructure.Persistence.Stores;
public sealed class TenantOperationsStore(PlatformTenantDbContext db) : ITenantOperationsReader, ITenantOperationsWriter
{
    public Task<Tenant?> TenantAsync(Guid id, CancellationToken ct) => db.Tenants.AsNoTracking().SingleOrDefaultAsync(t => t.TenantId == id, ct);
    public Task<TenantSubscription[]> SubscriptionsAsync(Guid id, CancellationToken ct) => db.TenantSubscriptions.AsNoTracking().Where(t => t.TenantId == id).ToArrayAsync(ct);
    public Task<FeatureDefinition[]> FeaturesAsync(CancellationToken ct) => db.FeatureDefinitions.AsNoTracking().ToArrayAsync(ct);
    public Task<Guid[]> PlanFeaturesAsync(Guid id, CancellationToken ct) => db.PlanVersionFeatures.AsNoTracking().Where(p => p.PlanVersionId == id).Select(p => p.FeatureId).ToArrayAsync(ct);
    public Task<TenantSetting[]> PreferencesAsync(Guid id, CancellationToken ct) => db.TenantSettings.Where(t => t.TenantId == id).ToArrayAsync(ct);
    public Task<PlanVersionQuota[]> PlanQuotasAsync(Guid id, CancellationToken ct) => db.PlanVersionQuotas.AsNoTracking().Include(p => p.Quota).Where(p => p.PlanVersionId == id).ToArrayAsync(ct);
    public Task<Guid?> OwnerAsync(Guid id, CancellationToken ct) => db.AssociationRegistrations.Where(r => r.ApprovedTenantId == id).Select(r => (Guid? )r.SubmittedByAccountId).SingleOrDefaultAsync(ct);
    public Task<AssociationVerification[]> OwnedSuspensionsAsync(Guid id, CancellationToken ct) => db.AssociationVerifications.Where(v => v.TenantId == id && v.SuspendedByCase).ToArrayAsync(ct);
    public Task<AssociationVerification[]> OpenRequestsAsync(Guid id, CancellationToken ct) => db.AssociationVerifications.Where(v => v.TenantId == id && v.Kind == Domain.Enums.AssociationVerificationKind.REVERIFICATION
        && (v.Status == Domain.Enums.AssociationVerificationStatus.DRAFT || v.Status == Domain.Enums.AssociationVerificationStatus.NEED_MORE_INFO)).ToArrayAsync(ct);
    public async Task<T> InLockAsync<T>(Guid id, Func<Tenant?, Task<T>> work, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        try
        {
            IQueryable<Tenant> query = db.Tenants;
            if (db.Database.IsNpgsql())
                query = db.Tenants.FromSqlInterpolated($"SELECT * FROM tenants WHERE tenant_id = {id} FOR UPDATE");
            var tenant = await query.Include(t => t.Subscriptions).Include(t => t.StatusHistory).AsSplitQuery().SingleOrDefaultAsync(t => t.TenantId == id, ct);
            var result = await work(tenant);
            await transaction.CommitAsync(ct);
            return result;
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None);
            throw;
        }
    }

    public async Task SaveAsync(string? conflictMessage, CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException exception)when (conflictMessage is not null)
        {
            throw new ConflictException(conflictMessage, exception);
        }
    }

    public void AddPreference(TenantSetting setting) => db.TenantSettings.Add(setting);
    public void AddOutbox(OutboxMessage message) => db.OutboxMessages.Add(message);
}
