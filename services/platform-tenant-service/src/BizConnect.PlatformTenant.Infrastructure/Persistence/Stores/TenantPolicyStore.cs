using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.PlatformCatalog;
using BizConnect.PlatformTenant.Application.Features.TenantOperations.Queries.ResolveTenantFeatures;
using BizConnect.PlatformTenant.Application.Features.TenantOperations.Queries.ResolveTenantQuotas;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using MediatR;
using System.Data;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.PlatformTenant.Infrastructure.Persistence.Stores;
public sealed class TenantPolicyStore(PlatformTenantDbContext db) : ITenantPolicyStore
{
    public async Task<T> InSnapshotAsync<T>(Func<Task<T>> work, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(db.Database.IsNpgsql() ? IsolationLevel.RepeatableRead : IsolationLevel.Serializable, ct);
        var result = await work();
        await tx.CommitAsync(ct);
        return result;
    }

    public Task<Tenant?> TenantAsync(Guid id, CancellationToken ct) => db.Tenants.AsNoTracking().SingleOrDefaultAsync(t => t.TenantId == id, ct);
    public Task<TenantSubscription[]> TermsAsync(Guid id, bool activeOnly, CancellationToken ct) => db.TenantSubscriptions.AsNoTracking().Where(t => t.TenantId == id && (!activeOnly || t.Status == TenantSubscriptionStatus.ACTIVE)).ToArrayAsync(ct);
}
