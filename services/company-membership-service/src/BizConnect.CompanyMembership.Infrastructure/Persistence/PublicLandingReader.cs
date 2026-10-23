using BizConnect.CompanyMembership.Application.PublicLanding;
using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.CompanyMembership.Infrastructure.Persistence;

public sealed class PublicLandingReader(CompanyMembershipDbContext db, MembershipPromotionService promotions) : IPublicLandingReader
{
    public async Task<PublicLandingView> ReadAsync(Guid tenantId, int featuredLimit, CancellationToken ct)
    {
        var packages = await db.MembershipPackages.AsNoTracking().Where(x => x.TenantId == tenantId && x.Status == ActiveStatus.ACTIVE)
            .OrderBy(x => x.Price).ThenBy(x => x.Name).ToListAsync(ct);
        await promotions.HydrateAsync(packages, ct);
        var versions = packages.Where(x => x.CurrentVersionId != null).Select(x => x.CurrentVersionId!.Value).ToArray();
        var offers = await db.MembershipPackageVersions.AsNoTracking().Where(x => versions.Contains(x.PackageVersionId)).ToDictionaryAsync(x => x.PackageVersionId, ct);
        var members = db.Memberships.AsNoTracking().Where(x => x.TenantId == tenantId && x.Status == MembershipStatus.ACTIVE);
        var featured = featuredLimit == 0 ? [] : await (
            from m in members
            join c in db.Companies.AsNoTracking() on m.CompanyId equals c.CompanyId
            where c.Status == CompanyStatus.ACTIVE
            orderby c.DisplayName, c.CompanyId
            select new PublicMember(c.CompanyId, c.DisplayName)).Take(featuredLimit).ToListAsync(ct);
        return new(tenantId,
            packages.Select(p => new PublicPackage(p.PackageId, p.Name, p.Description, p.Price, p.BillingCycle,
                offers.TryGetValue(p.CurrentVersionId ?? Guid.Empty, out var version)
                    ? PackageAllowances.Rules.Where(rule => rule.Limit(version) != 0)
                        .Select(rule => new PublicPackageLimit(rule.FieldName, rule.Name, rule.Unit, rule.Limit(version), rule.PeriodLabel)).ToArray()
                    : [], p.Promotion)).ToArray(),
            await members.CountAsync(ct), featured);
    }
}
