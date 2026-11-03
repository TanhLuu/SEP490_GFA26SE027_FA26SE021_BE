using Microsoft.EntityFrameworkCore;
using BizConnect.PlatformTenant.Application.Features.SubscriptionInvoices;
using BizConnect.PlatformTenant.Domain.Entities;

namespace BizConnect.PlatformTenant.Infrastructure.Persistence.Stores;

public sealed class SubscriptionInvoiceCancellationStore(PlatformTenantDbContext db) : ISubscriptionInvoiceCancellationStore
{
    public async Task InTenantLockAsync(Guid tenantId, Func<Tenant?, CancellationToken, Task> work, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var query = db.Tenants.AsQueryable();
        if (db.Database.IsNpgsql())
            query = db.Tenants.FromSqlInterpolated($"SELECT * FROM tenants WHERE tenant_id = {tenantId} FOR UPDATE");
        var tenant = await query.Include(t => t.Subscriptions).ThenInclude(s => s.PlanVersion).AsSplitQuery().SingleOrDefaultAsync(t => t.TenantId == tenantId, ct);
        await work(tenant, ct);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }

    public Task<AssociationRegistration?> RegistrationAsync(Guid tenantId, CancellationToken ct) =>
        db.AssociationRegistrations.SingleOrDefaultAsync(a => a.ApprovedTenantId == tenantId, ct);
}
