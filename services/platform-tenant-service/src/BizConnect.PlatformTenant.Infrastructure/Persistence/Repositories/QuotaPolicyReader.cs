using System.Data;
using BizConnect.PlatformTenant.Application.PlatformCatalog;
using BizConnect.PlatformTenant.Application.Tenants;
using BizConnect.PlatformTenant.Domain.Enums;
using Microsoft.EntityFrameworkCore;
namespace BizConnect.PlatformTenant.Infrastructure.Persistence.Repositories;

public sealed class QuotaPolicyReader(PlatformTenantDbContext db, TimeProvider clock) : IQuotaPolicyReader
{
    public async Task<QuotaPolicy> ReadAsync(Guid tenantId, string code, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(db.Database.IsNpgsql() ? IsolationLevel.RepeatableRead : IsolationLevel.Serializable, ct);
        var tenant = await db.Tenants.AsNoTracking().SingleOrDefaultAsync(t => t.TenantId == tenantId, ct);
        var terms = await db.TenantSubscriptions.AsNoTracking().Where(s => s.TenantId == tenantId).ToArrayAsync(ct);
        var overrides = await db.TenantQuotaOverrides.AsNoTracking().Where(o => o.TenantId == tenantId).ToArrayAsync(ct);
        var at = clock.GetUtcNow();
        var current = CurrentSubscriptionResolver.Resolve(terms, at);
        var operational = tenant?.Status == TenantStatus.ACTIVE && current is not null;
        var featureCode = ImplementedCatalog.Definition.Quotas.SingleOrDefault(q => q.Code == code)?.FeatureCode;
        if (operational && featureCode is not null && !ImplementedCatalog.Definition.Features.Any(f => f.Code == featureCode && f.IsCore))
        {
            var effective = await new TenantOperationsRepository(db).GetEffectiveFeaturesAsync(tenantId, at, ct);
            operational = effective.Features.SingleOrDefault(f => f.Code == featureCode)?.OperationalEnabled == true;
        }
        decimal? limit = null;
        if (operational)
            limit = (await new TenantOperationsRepository(db).GetEffectiveQuotasAsync(tenantId, at, ct))
                .Quotas.SingleOrDefault(q => q.Code == code)?.LimitValue;
        var until = at.AddSeconds(10);
        var featureOverrides = await db.TenantFeatureOverrides.AsNoTracking().Where(o => o.TenantId == tenantId).ToArrayAsync(ct);
        foreach (var boundary in terms.SelectMany(t => new DateTimeOffset?[] { t.StartsAt, t.EndsAt })
                     .Concat(overrides.SelectMany(o => new DateTimeOffset?[] { o.EffectiveFrom, o.EffectiveTo }))
                     .Concat(featureOverrides.SelectMany(o => new DateTimeOffset?[] { o.EffectiveFrom, o.EffectiveTo })))
            if (boundary is { } time && time > at && time < until) until = time;
        await tx.CommitAsync(ct);
        return new(tenantId, code, operational, limit, at, until);
    }
}
