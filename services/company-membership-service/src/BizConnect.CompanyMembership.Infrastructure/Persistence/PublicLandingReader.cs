using BizConnect.CompanyMembership.Application.PublicLanding;
using BizConnect.CompanyMembership.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.CompanyMembership.Infrastructure.Persistence;

public sealed class PublicLandingReader(CompanyMembershipDbContext db) : IPublicLandingReader
{
    public async Task<PublicLandingView> ReadAsync(Guid tenantId, int featuredLimit, CancellationToken ct)
    {
        var packages = await db.MembershipPackages.AsNoTracking().Where(x => x.TenantId == tenantId && x.Status == ActiveStatus.ACTIVE)
            .OrderBy(x => x.Price).ThenBy(x => x.Name).ToListAsync(ct);
        var versions = packages.Where(x => x.CurrentVersionId != null).Select(x => x.CurrentVersionId!.Value).ToArray();
        // The limits a buyer gets today: exactly the current version's included benefits. A benefit SA stopped
        // offering stays frozen in the versions that have it, so it is still part of what the package delivers.
        var limits = await (from b in db.MembershipPackageVersionBenefits.AsNoTracking()
                            join d in db.MembershipBenefitDefinitions.AsNoTracking() on b.BenefitCode equals d.Code
                            where versions.Contains(b.PackageVersionId) && b.Included
                            orderby d.DisplayOrder, d.Code
                            select new { b.PackageVersionId, d.Name, d.Unit, b.LimitValue, b.ResetPeriod }).ToListAsync(ct);
        var members = db.Memberships.AsNoTracking().Where(x => x.TenantId == tenantId && x.Status == MembershipStatus.ACTIVE);
        var featured = featuredLimit == 0 ? [] : await (
            from m in members
            join c in db.Companies.AsNoTracking() on m.CompanyId equals c.CompanyId
            where c.Status == CompanyStatus.ACTIVE && db.CompanyVisibilityPolicies.Any(p => p.CompanyId == c.CompanyId &&
                p.ResourceType == VisibilityResourceType.PROFILE && p.VisibilityLevel == VisibilityLevel.PUBLIC)
            orderby c.DisplayName, c.CompanyId
            select new PublicMember(c.CompanyId, c.DisplayName, c.WebsiteUrl)).Take(featuredLimit).ToListAsync(ct);
        return new(tenantId,
            packages.Select(p => new PublicPackage(p.PackageId, p.Name, p.Description, p.Price, p.BillingCycle, p.Benefits,
                limits.Where(l => l.PackageVersionId == p.CurrentVersionId)
                    .Select(l => new PublicBenefitLimit(l.Name, l.Unit, l.LimitValue, l.ResetPeriod.ToString())).ToArray())).ToArray(),
            await members.CountAsync(ct), featured);
    }
}
