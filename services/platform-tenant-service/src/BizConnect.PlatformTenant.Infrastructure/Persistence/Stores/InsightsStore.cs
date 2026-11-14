using Microsoft.EntityFrameworkCore;
using BizConnect.PlatformTenant.Application.Features.Insights;
using BizConnect.PlatformTenant.Domain.Entities;

namespace BizConnect.PlatformTenant.Infrastructure.Persistence.Stores;
public sealed class InsightsStore(PlatformTenantDbContext db) : IInsightsStore
{
    public Task<TenantStatusHistory[]> HistoryAsync(Guid? tenant, Guid? after, int size, CancellationToken ct) => db.TenantStatusHistory.AsNoTracking().Where(h => (tenant == null || h.TenantId == tenant) && (after == null || h.HistoryId.CompareTo(after.Value) > 0)).OrderBy(h => h.HistoryId).Take(size + 1).ToArrayAsync(ct);
    public Task<AdminActivity[]> AdminActivityAsync(Guid? tenant, Guid? after, int size, CancellationToken ct) => db.AdminActivities.AsNoTracking().Where(x => x.TenantId == tenant && (after == null || x.AdminActivityId.CompareTo(after.Value) > 0)).OrderBy(x => x.AdminActivityId).Take(size + 1).ToArrayAsync(ct);
}
