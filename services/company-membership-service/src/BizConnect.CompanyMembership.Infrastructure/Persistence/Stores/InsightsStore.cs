using System.Data;
using BizConnect.CompanyMembership.Application.Features.Insights;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.CompanyMembership.Infrastructure.Persistence.Stores;
public sealed class InsightsStore(CompanyMembershipDbContext db) : IInsightsStore
{
    public async Task<T> InSnapshotAsync<T>(Func<DateTimeOffset, CancellationToken, Task<T>> work, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        var captured = await db.Database.SqlQueryRaw<DateTimeOffset>("SELECT transaction_timestamp() AS \"Value\"").SingleAsync(ct);
        var result = await work(captured, ct);
        await tx.CommitAsync(ct);
        return result;
    }

    public Task<int> CreatedCountAsync(Guid tenant, DateTimeOffset start, DateTimeOffset end, CancellationToken ct) => db.Memberships.AsNoTracking().CountAsync(x => x.TenantId == tenant && x.CreatedAt >= start && x.CreatedAt < end, ct);
    public Task<int> StatusCountAsync(Guid tenant, MembershipStatus status, CancellationToken ct) => db.Memberships.AsNoTracking().CountAsync(x => x.TenantId == tenant && x.Status == status, ct);
    public async Task<MembershipPackageCount[]> PackageCountsAsync(Guid tenant, CancellationToken ct)
    {
        // Order and count in SQL; a record constructor cannot be ordered by EF, so map after reading.
        var rows = await (
            from m in db.Memberships.AsNoTracking()
            join t in db.MembershipPackages on m.PackageId equals t.PackageId
            where m.TenantId == tenant && m.Status == MembershipStatus.ACTIVE
            group m by new { m.PackageId, t.Name } into g
            orderby g.Key.PackageId
            select new { g.Key.PackageId, g.Key.Name, Count = g.Count() }).Take(101).ToArrayAsync(ct);
        return rows.Select(x => new MembershipPackageCount(x.PackageId, x.Name, x.Count)).ToArray();
    }
    public Task<MembershipHistory[]> HistoryAsync(Guid tenant, Guid? after, int size, CancellationToken ct) => (
        from h in db.MembershipHistories.AsNoTracking()join m in db.Memberships on h.MembershipId equals m.MembershipId
        where m.TenantId == tenant && (after == null || h.HistoryId.CompareTo(after.Value) > 0)orderby h.HistoryId
        select h).Take(size + 1).ToArrayAsync(ct);
    public Task<AdminActivity[]> AdminActivityAsync(Guid? tenant, Guid? after, int size, CancellationToken ct) => db.AdminActivities.AsNoTracking()
        .Where(x => x.TenantId == tenant && (after == null || x.AdminActivityId.CompareTo(after.Value) > 0))
        .OrderBy(x => x.AdminActivityId).Take(size + 1).ToArrayAsync(ct);
}
