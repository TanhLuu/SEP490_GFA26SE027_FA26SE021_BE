using System.Data;
using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Application.Features.B2B;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
namespace BizConnect.CompanyMembership.Infrastructure.Business;
// Read-only owner snapshot. Profile children share Company.Version; memberships retain their own versions.
public sealed class B2BSnapshotReader(CompanyMembershipDbContext db) : IB2BSnapshotReader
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
        var policies = await db.CompanyVisibilityPolicies.AsNoTracking().Where(x => ids.Contains(x.CompanyId) && x.ResourceType == VisibilityResourceType.PROFILE).ToArrayAsync(ct);
        var industries = await (from link in db.CompanyIndustrys.AsNoTracking() join i in db.Industries.AsNoTracking() on link.IndustryId equals i.IndustryId
            where ids.Contains(link.CompanyId) orderby link.CompanyId, i.IndustryId select new { link.CompanyId, Item = new B2BIndustry(i.IndustryId, i.Name, link.IsPrimary) }).Take(10001).ToArrayAsync(ct);
        var capabilities = await db.CompanyCapabilities.AsNoTracking().Where(x => ids.Contains(x.CompanyId)).OrderBy(x => x.CompanyId).ThenBy(x => x.CapabilityId).Take(100001).ToArrayAsync(ct);
        var memberships = await db.Memberships.AsNoTracking().Where(x => ids.Contains(x.CompanyId)).OrderBy(x => x.CompanyId).ThenBy(x => x.MembershipId).Take(100001).ToArrayAsync(ct);
        if (industries.Length > 10000 || capabilities.Length > 100000 || memberships.Length > 100000) throw new BusinessException(503, "B2B_SNAPSHOT_TOO_LARGE");
        var result = rows.Select(c =>
        {
            var visibility = policies.SingleOrDefault(x => x.CompanyId == c.CompanyId)?.VisibilityLevel ?? VisibilityLevel.PRIVATE;
            var i = industries.Where(x => x.CompanyId == c.CompanyId).Select(x => x.Item).ToArray();
            var caps = capabilities.Where(x => x.CompanyId == c.CompanyId).Select(x => new B2BCapability(x.CapabilityId,
                x.VisibilityLevel is VisibilityLevel.PUBLIC or VisibilityLevel.ASSOCIATION_MEMBERS ? x.Name : "[redacted]",
                x.VisibilityLevel is VisibilityLevel.PUBLIC or VisibilityLevel.ASSOCIATION_MEMBERS ? x.Description : "", Map(x.VisibilityLevel), x.Status.ToString())).ToArray();
            // The expiry worker persists status and increments Version together. Never publish
            // changing clock-derived content under the same projection source version.
            var members = memberships.Where(x => x.CompanyId == c.CompanyId).Select(x => new B2BMembership(x.MembershipId, x.TenantId, x.PackageId, x.Status.ToString(), x.Version, x.UpdatedAt)).ToArray();
            if (i.Length > 100 || caps.Length > 1000 || members.Length > 1000) throw new BusinessException(503, "B2B_SNAPSHOT_TOO_LARGE");
            return new B2BCompanySnapshot(c.CompanyId, c.DisplayName, c.Description, c.LogoObjectKey, Map(visibility), c.Status.ToString(), c.Version, c.UpdatedAt, i, caps, members);
        }).ToArray();
        await tx.CommitAsync(ct); return result;
    }
    private static string Map(VisibilityLevel visibility) => visibility == VisibilityLevel.ASSOCIATION_MEMBERS ? "MEMBERS_ONLY" : visibility.ToString();
}
