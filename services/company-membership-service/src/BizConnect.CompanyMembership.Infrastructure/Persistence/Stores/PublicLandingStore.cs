using BizConnect.CompanyMembership.Application.Features.PublicLanding;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.CompanyMembership.Infrastructure.Persistence.Stores;
public sealed class PublicLandingStore(CompanyMembershipDbContext db) : IPublicLandingStore
{
    public Task<List<MembershipPackage>> PackagesAsync(Guid tenant, CancellationToken ct) => db.MembershipPackages.AsNoTracking().Where(x => x.TenantId == tenant && x.Status == ActiveStatus.ACTIVE).OrderBy(x => x.Price).ThenBy(x => x.Name).ToListAsync(ct);
    public Task<Dictionary<Guid, MembershipPackageVersion>> VersionsAsync(Guid[] ids, CancellationToken ct) => db.MembershipPackageVersions.AsNoTracking().Where(x => ids.Contains(x.PackageVersionId)).ToDictionaryAsync(x => x.PackageVersionId, ct);
    public async Task<IReadOnlyList<PublicMember>> FeaturedAsync(Guid tenant, int limit, CancellationToken ct)
    {
        var members = db.Memberships.AsNoTracking().Where(x => x.TenantId == tenant && x.Status == MembershipStatus.ACTIVE);
        return limit == 0 ? [] : await (
            from m in members
            join c in db.Companies.AsNoTracking()on m.CompanyId equals c.CompanyId
            where c.Status == CompanyStatus.ACTIVE
            orderby c.DisplayName, c.CompanyId
            select new PublicMember(c.CompanyId, c.DisplayName)).Take(limit).ToListAsync(ct);
    }

    public Task<int> ActiveCountAsync(Guid tenant, CancellationToken ct) => db.Memberships.AsNoTracking().Where(x => x.TenantId == tenant && x.Status == MembershipStatus.ACTIVE).CountAsync(ct);
}
