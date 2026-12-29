using BizConnect.CompanyMembership.Application.Features.Insights;
using BizConnect.CompanyMembership.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.CompanyMembership.Infrastructure.Persistence.Stores;
public sealed class InsightsStore(CompanyMembershipDbContext db) : IInsightsStore
{
    public Task<MembershipHistory[]> HistoryAsync(Guid tenant, Guid? after, int size, CancellationToken ct) => (
        from h in db.MembershipHistories.AsNoTracking()join m in db.Memberships on h.MembershipId equals m.MembershipId
        where m.TenantId == tenant && (after == null || h.HistoryId.CompareTo(after.Value) > 0)orderby h.HistoryId
        select h).Take(size + 1).ToArrayAsync(ct);
    public Task<AdminActivity[]> AdminActivityAsync(Guid? tenant, Guid? after, int size, CancellationToken ct) => db.AdminActivities.AsNoTracking()
        .Where(x => x.TenantId == tenant && (after == null || x.AdminActivityId.CompareTo(after.Value) > 0))
        .OrderBy(x => x.AdminActivityId).Take(size + 1).ToArrayAsync(ct);
}
