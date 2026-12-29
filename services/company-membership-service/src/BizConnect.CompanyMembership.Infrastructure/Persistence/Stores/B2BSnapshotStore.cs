using System.Data;
using BizConnect.CompanyMembership.Application.Features.B2B;
using BizConnect.CompanyMembership.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using BizConnect.Tenancy;

namespace BizConnect.CompanyMembership.Infrastructure.Persistence.Stores;
// Read-only owner snapshot. Profile children share Company.Version; memberships retain their own versions.
public sealed class B2BSnapshotStore(CompanyMembershipDbContext db, TenantFanOut? associations = null) : IB2BSnapshotStore
{
    private sealed record MemberRow(BizConnect.CompanyMembership.Domain.Entities.Membership Member, DateTimeOffset? LastCancellation);

    public async Task<T> ReadAsync<T>(Guid? companyId, Guid? after, int? size, Func<B2BSnapshotBatch, T> select, CancellationToken ct, Guid? tenant = null)
    {
        await using var tx = await db.Database.BeginTransactionAsync(db.Database.IsNpgsql() ? IsolationLevel.RepeatableRead : IsolationLevel.Serializable, ct);
        var companies = db.Companies.AsNoTracking().AsQueryable();
        if (companyId is not null)
            companies = companies.Where(x => x.CompanyId == companyId);
        else if (tenant is { } one)
        {
            // One association's directory: every company with a membership there, in any status.
            Guid[] members;
            using (TenantData.ForTenant(one))
                members = await db.Memberships.AsNoTracking().Where(x => x.TenantId == one && (after == null || x.CompanyId.CompareTo(after.Value) > 0))
                    .Select(x => x.CompanyId).Distinct().OrderBy(x => x).Take(size ?? int.MaxValue).ToArrayAsync(ct);
            companies = companies.Where(x => members.Contains(x.CompanyId)).OrderBy(x => x.CompanyId);
        }
        else
            companies = companies.Where(x => after == null || x.CompanyId.CompareTo(after.Value) > 0).OrderBy(x => x.CompanyId);
        if (size is not null)
            companies = companies.Take(size.Value);
        var rows = await companies.ToArrayAsync(ct);
        if (rows.Length == 0)
        {
            var empty = select(new(rows, [], []));
            await tx.CommitAsync(ct);
            return empty;
        }
        var ids = rows.Select(x => x.CompanyId).ToArray();
        var industries = await (
            from link in db.CompanyIndustrys.AsNoTracking()join i in db.Industries.AsNoTracking()on link.IndustryId equals i.IndustryId
            where ids.Contains(link.CompanyId)orderby link.CompanyId, i.IndustryId
            select new B2BIndustryLink(link.CompanyId, new B2BIndustry(i.IndustryId, i.Name))).Take(10001).ToArrayAsync(ct);
        // A company's memberships live with each of its associations.
        async Task<IEnumerable<MemberRow>> MembershipsAsync(CancellationToken token) => await db.Memberships.AsNoTracking()
            .Where(x => ids.Contains(x.CompanyId)).OrderBy(x => x.CompanyId).ThenBy(x => x.MembershipId).Take(100001)
            .Select(x => new MemberRow(new BizConnect.CompanyMembership.Domain.Entities.Membership
            {
                MembershipId = x.MembershipId, CompanyId = x.CompanyId, TenantId = x.TenantId,
                PackageId = x.PackageId, Status = x.Status, Version = x.Version, UpdatedAt = x.UpdatedAt
            }, db.MembershipHistories.Where(h => h.MembershipId == x.MembershipId &&
                h.ToStatus == BizConnect.CompanyMembership.Domain.Enums.MembershipStatus.CANCELLED)
                .Max(h => (DateTimeOffset?)h.OccurredAt))).ToArrayAsync(token);
        var memberships = (associations is null ? [..await MembershipsAsync(ct)] : await associations.CollectAsync(await associations.ReadyTenantsAsync(CompanyTenants.Index, ids, ct), MembershipsAsync, ct)).OrderBy(x => x.Member.CompanyId).ThenBy(x => x.Member.MembershipId).ToArray();
        var result = select(new(rows, industries, memberships.Select(x => x.Member).ToArray(),
            memberships.ToDictionary(x => x.Member.MembershipId, x => x.LastCancellation)));
        await tx.CommitAsync(ct);
        return result;
    }
}
