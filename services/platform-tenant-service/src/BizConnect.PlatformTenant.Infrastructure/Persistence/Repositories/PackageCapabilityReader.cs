using System.Data;
using BizConnect.PlatformTenant.Application.PlatformCatalog;
using BizConnect.PlatformTenant.Application.Tenants;
using BizConnect.PlatformTenant.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.PlatformTenant.Infrastructure.Persistence.Repositories;

public sealed class PackageCapabilityReader(PlatformTenantDbContext db, TimeProvider clock) : IPackageCapabilityReader
{
    public async Task<PackageCapability> ReadAsync(Guid tenant, string code, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(db.Database.IsNpgsql()
            ? IsolationLevel.RepeatableRead : IsolationLevel.Serializable, ct);
        var state = await db.Tenants.AsNoTracking().SingleOrDefaultAsync(t => t.TenantId == tenant, ct);
        var terms = await db.TenantSubscriptions.AsNoTracking().Where(s => s.TenantId == tenant).ToArrayAsync(ct);
        var overrides = await db.TenantFeatureOverrides.AsNoTracking().Where(o => o.TenantId == tenant).ToArrayAsync(ct);
        var at = clock.GetUtcNow();
        var operational = state?.Status == TenantStatus.ACTIVE && CurrentSubscriptionResolver.Resolve(terms, at) is not null;
        var definition = ImplementedCatalog.Definition.Features.SingleOrDefault(f => f.Code == code);
        var enabled = false;
        if (operational && definition is not null)
            enabled = definition.IsCore || (await new TenantOperationsRepository(db).GetEffectiveFeaturesAsync(tenant, at, ct))
                .Features.SingleOrDefault(f => f.Code == code)?.OperationalEnabled == true;
        var until = at.AddSeconds(10);
        foreach (var boundary in terms.SelectMany(t => new DateTimeOffset?[] { t.StartsAt, t.EndsAt })
                     .Concat(overrides.SelectMany(o => new DateTimeOffset?[] { o.EffectiveFrom, o.EffectiveTo })))
            if (boundary is { } time && time > at && time < until) until = time;
        await tx.CommitAsync(ct);
        return new(tenant, code, enabled, at, until);
    }
}
