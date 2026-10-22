using System.Data;
using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Application.Features.B2B;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using BizConnect.Tenancy;
namespace BizConnect.CompanyMembership.Infrastructure.Business;
// Read-only owner snapshot. Profile children share Company.Version; memberships retain their own versions.
public sealed class B2BSnapshotReader(CompanyMembershipDbContext db, TenantFanOut? associations = null) : IB2BSnapshotReader
{
    public async Task<IReadOnlyList<B2BCompanySnapshot>> PageAsync(Guid? after, int size, CancellationToken ct)
    {
        if (size is < 1 or > 100 || after == Guid.Empty) throw new BusinessException(400, "INVALID_PAGINATION");
        return await ReadPageAsync(db.Companies.AsNoTracking().Where(x => after == null || x.CompanyId.CompareTo(after.Value) > 0).OrderBy(x => x.CompanyId).Take(size), ct);
    }
    public async Task<B2BCompanySnapshot> ReadAsync(Guid company, CancellationToken ct) =>
        (await ReadPageAsync(db.Companies.AsNoTracking().Where(x => x.CompanyId == company), ct)).SingleOrDefault() ?? throw new BusinessException(404, "COMPANY_NOT_FOUND");
    private async Task<IReadOnlyList<B2BCompanySnapshot>> ReadPageAsync(IQueryable<BizConnect.CompanyMembership.Domain.Entities.Company> companies, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(db.Database.IsNpgsql() ? IsolationLevel.RepeatableRead : IsolationLevel.Serializable, ct);
        var rows = await companies.ToArrayAsync(ct); var ids = rows.Select(x => x.CompanyId).ToArray();
        var industries = await (from link in db.CompanyIndustrys.AsNoTracking() join i in db.Industries.AsNoTracking() on link.IndustryId equals i.IndustryId
            where ids.Contains(link.CompanyId) orderby link.CompanyId, i.IndustryId select new { link.CompanyId, Item = new B2BIndustry(i.IndustryId, i.Name) }).Take(10001).ToArrayAsync(ct);
        // A company's memberships live with each of its associations.
        async Task<IEnumerable<BizConnect.CompanyMembership.Domain.Entities.Membership>> MembershipsAsync(CancellationToken token) =>
            await db.Memberships.AsNoTracking().Where(x => ids.Contains(x.CompanyId)).OrderBy(x => x.CompanyId).ThenBy(x => x.MembershipId).Take(100001).ToArrayAsync(token);
        var memberships = (associations is null ? [.. await MembershipsAsync(ct)] : await associations.CollectAsync(MembershipsAsync, ct))
            .OrderBy(x => x.CompanyId.ToString("D"), StringComparer.Ordinal).ThenBy(x => x.MembershipId.ToString("D"), StringComparer.Ordinal).ToArray();
        if (industries.Length > 10000 || memberships.Length > 100000) throw new BusinessException(503, "B2B_SNAPSHOT_TOO_LARGE");
        var result = rows.Select(c =>
        {
            var i = industries.Where(x => x.CompanyId == c.CompanyId).Select(x => x.Item).ToArray();
            // The expiry worker persists status and increments Version together. Never publish
            // changing clock-derived content under the same projection source version.
            var members = memberships.Where(x => x.CompanyId == c.CompanyId).Select(x => new B2BMembership(x.MembershipId, x.TenantId, x.PackageId, x.Status.ToString(), x.Version, x.UpdatedAt)).ToArray();
            if (i.Length > 100 || members.Length > 1000) throw new BusinessException(503, "B2B_SNAPSHOT_TOO_LARGE");
            return new B2BCompanySnapshot(c.CompanyId, c.DisplayName, c.Description, c.LogoObjectKey, c.Status.ToString(), c.Version, c.UpdatedAt, i, members);
        }).ToArray();
        await tx.CommitAsync(ct); return result;
    }
}
