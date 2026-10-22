using System.Data;
using BizConnect.PlatformTenant.Application.Tenants;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Infrastructure.Persistence;
using BizConnect.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.PlatformTenant.Infrastructure;

/// <summary>Own database only, system scope. Storage/AI panels use their existing authorized APIs separately.</summary>
public sealed class PlatformOverviewReader(PlatformTenantDbContext db, TimeProvider clock) : IPlatformOverviewReader
{
    public async Task<PlatformOverview> ReadAsync(CancellationToken ct)
    {
        using var scope = TenantData.ForSystem();
        await using var transaction = db.Database.IsNpgsql()
            ? await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct) : null;
        var now = clock.GetUtcNow();
        var counts = await db.Tenants.AsNoTracking().GroupBy(x => x.Status)
            .Select(x => new { Status = x.Key, Count = x.Count() }).ToArrayAsync(ct);
        var terms = await db.TenantSubscriptions.AsNoTracking()
            .Where(x => (x.Status == TenantSubscriptionStatus.ACTIVE ||
                x.Status == TenantSubscriptionStatus.PENDING_PAYMENT && x.Operation != SubscriptionOperation.INITIAL && x.BillingInvoiceId != null)
                && x.EndsAt > now && x.Tenant.Status == TenantStatus.ACTIVE)
            .Select(x => new { x.TenantId, x.StartsAt, x.EndsAt, x.Status }).ToArrayAsync(ct);
        var expiring = terms.GroupBy(x => x.TenantId).Count(group =>
            group.Any(x => x.Status == TenantSubscriptionStatus.ACTIVE && x.StartsAt <= now) &&
            SubscriptionCoverage.EndsAt(group.Select(x => (x.StartsAt, x.EndsAt)), now) is { } until && until <= now.AddDays(30));
        if (transaction is not null) await transaction.CommitAsync(ct);
        int Count(TenantStatus status) => counts.SingleOrDefault(x => x.Status == status)?.Count ?? 0;
        return new(now, counts.Sum(x => x.Count), Count(TenantStatus.ACTIVE), expiring, Count(TenantStatus.PROVISIONING),
            Enum.GetValues<TenantStatus>().Select(x => new TenantStatusCount(x.ToString(), Count(x))).ToArray());
    }
}
