using BizConnect.CommunityEvent.Application.Features.Insights;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.CommunityEvent.Infrastructure.Persistence.Stores;
public sealed class InsightsStore(CommunityEventDbContext db) : IInsightsStore
{
    public async Task<IReadOnlyList<InsightEvidenceSource>> EventEvidenceAsync(Guid tenant, Guid? after, int take, CancellationToken ct) => await db.Events.AsNoTracking().Where(x => x.TenantId == tenant && (after == null || x.EventId.CompareTo(after.Value) > 0)).OrderBy(x => x.EventId).Select(x => new InsightEvidenceSource(x.EventId, x.EventId, x.CreatedAt, x.CreatedByAccountId)).Take(take).ToArrayAsync(ct);
    public async Task<IReadOnlyList<InsightEvidenceSource>> AttendanceEvidenceAsync(Guid tenant, Guid? after, int take, CancellationToken ct) => await (
        from a in db.Attendances.AsNoTracking()join e in db.Events on a.EventId equals e.EventId
        where e.TenantId == tenant && (after == null || a.AttendanceId.CompareTo(after.Value) > 0)orderby a.AttendanceId
        select new InsightEvidenceSource(a.AttendanceId, a.EventId, a.CheckedInAt, a.CheckedInByAccountId)).Take(take).ToArrayAsync(ct);
    public async Task<IReadOnlyList<BizConnect.CommunityEvent.Domain.Integration.AdminActivity>> AdminActivityAsync(Guid tenant, Guid? after, int take, CancellationToken ct) =>
        await db.AdminActivities.AsNoTracking().Where(x => x.TenantId == tenant && (after == null || x.AdminActivityId.CompareTo(after.Value) > 0))
            .OrderBy(x => x.AdminActivityId).Take(take).ToListAsync(ct);
}
