using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.IntegrationEvents;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.PlatformTenant.Infrastructure.Persistence.Stores;
public sealed class ManagedTenantStore(PlatformTenantDbContext db) : IManagedTenantStore
{
    public Task<AssociationRegistration?> RegistrationByTenantAsync(Guid tenant, CancellationToken ct) => db.AssociationRegistrations.AsNoTracking().SingleOrDefaultAsync(r => r.ApprovedTenantId == tenant, ct);
    public Task<AssociationRegistration?> RegistrationAsync(Guid id, bool locked, CancellationToken ct) => locked ? db.AssociationRegistrations.FromSqlInterpolated($"SELECT * FROM association_registrations WHERE association_registration_id = {id} FOR UPDATE").SingleOrDefaultAsync(ct) : db.AssociationRegistrations.AsNoTracking().SingleOrDefaultAsync(r => r.AssociationRegistrationId == id, ct);
    public Task<Tenant> LockTenantAsync(Guid id, CancellationToken ct) => db.Tenants.FromSqlInterpolated($"SELECT * FROM tenants WHERE tenant_id = {id} FOR UPDATE").SingleAsync(ct);
    public Task<bool> LegalApprovedAsync(Guid id, CancellationToken ct) => AssociationLegalQueries.ApprovedAsync(db, id, ct);
    public Task<TenantSubscription?> InitialTermAsync(Guid tenant, CancellationToken ct) => db.TenantSubscriptions.SingleOrDefaultAsync(s => s.TenantId == tenant && s.Operation == SubscriptionOperation.INITIAL && s.Status != TenantSubscriptionStatus.CANCELLED, ct);
    public Task<PlanVersion?> VersionAsync(Guid id, CancellationToken ct) => db.PlanVersions.Include(v => v.Plan).SingleOrDefaultAsync(v => v.PlanVersionId == id, ct);
    public async Task<T> InTransactionAsync<T>(Guid? serializeKey, Func<Task<T>> work, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        // Serialize initial creation and duplicate requests in the owned database; no transaction spans IAM HTTP.
        if (serializeKey is { } key)
            await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtextextended({key.ToString()}, 0))", ct);
        var result = await work();
        await tx.CommitAsync(ct);
        return result;
    }

    public void Add(object entity) => db.Add(entity);
    public async Task SaveAsync(CancellationToken ct) => await db.SaveChangesAsync(ct);
}
