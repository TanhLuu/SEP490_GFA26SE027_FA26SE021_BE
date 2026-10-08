using BizConnect.B2BNetworking.Application;
using BizConnect.B2BNetworking.Domain;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.B2BNetworking.Infrastructure.Persistence;

public sealed class CompanyDirectoryRepository(B2BNetworkingDbContext db) : ICompanyDirectoryRepository
{
    public Task<bool> HasEligibleMembershipAsync(Guid tenantId, Guid companyId, CancellationToken cancellationToken) =>
        db.Memberships.AsNoTracking().AnyAsync(x => x.TenantId == tenantId && x.CompanyId == companyId &&
            x.Status == "ACTIVE" && db.Companies.Any(c => c.CompanyId == companyId && c.Status == "ACTIVE"), cancellationToken);
    private IQueryable<CompanySearchProjection> Visible(DirectoryAccess access) =>
        db.Companies.AsNoTracking().Where(x => x.Status == "ACTIVE" &&
            db.Memberships.Any(m => m.TenantId == access.TenantId && m.CompanyId == x.CompanyId && m.Status == "ACTIVE") &&
            (x.ProfileVisibility == "PUBLIC" ||
             x.ProfileVisibility == "MEMBERS_ONLY" && access.EligibleMember ||
             x.CompanyId == access.CompanyId && (x.ProfileVisibility == "PRIVATE" || x.ProfileVisibility == "CONNECTED_ONLY")));
    private IQueryable<CompanyCapabilityProjection> VisibleCapabilities(DirectoryAccess access) =>
        db.Capabilities.AsNoTracking().Where(x => x.Status == "ACTIVE" &&
            (x.VisibilityLevel == "PUBLIC" || x.VisibilityLevel == "MEMBERS_ONLY" && access.EligibleMember));
    public async Task<PagedResult<CompanyView>> SearchAsync(SearchCompaniesQuery query, DirectoryAccess access,
        CancellationToken cancellationToken)
    {
        var companies = Visible(access);
        var capabilities = VisibleCapabilities(access);
        if (!string.IsNullOrWhiteSpace(query.Keyword))
        {
            var keyword = query.Keyword.Trim().ToLowerInvariant();
            companies = companies.Where(x => x.DisplayName.ToLower().Contains(keyword) ||
                x.Description != null && x.Description.ToLower().Contains(keyword) ||
                db.Industries.Any(i => i.CompanyId == x.CompanyId && i.IndustryName.ToLower().Contains(keyword)) ||
                capabilities.Any(c => c.CompanyId == x.CompanyId && c.Name.ToLower().Contains(keyword)));
        }
        if (query.IndustryId is { } industryId)
            companies = companies.Where(x => db.Industries.Any(i => i.CompanyId == x.CompanyId && i.IndustryId == industryId));
        if (query.CapabilityId is { } capabilityId)
            companies = companies.Where(x => capabilities.Any(c => c.CompanyId == x.CompanyId && c.CapabilityId == capabilityId));
        if (!string.IsNullOrWhiteSpace(query.CapabilityKeyword))
        {
            var keyword = query.CapabilityKeyword.Trim().ToLowerInvariant();
            companies = companies.Where(x => capabilities.Any(c => c.CompanyId == x.CompanyId && c.Name.ToLower().Contains(keyword)));
        }
        var count = await companies.CountAsync(cancellationToken);
        var page = await companies.OrderBy(x => x.DisplayName).ThenBy(x => x.CompanyId)
            .Skip(new Pagination(query.Page, query.PageSize).Offset).Take(query.PageSize).ToListAsync(cancellationToken);
        return new PagedResult<CompanyView>(await EnrichAsync(page, access, cancellationToken), query.Page, query.PageSize, count);
    }
    public async Task<CompanyView?> GetAsync(Guid companyId, DirectoryAccess access, CancellationToken cancellationToken)
    {
        var company = await Visible(access).SingleOrDefaultAsync(x => x.CompanyId == companyId, cancellationToken);
        if (company is null) return null;
        return (await EnrichAsync([company], access, cancellationToken))[0];
    }
    private async Task<IReadOnlyList<CompanyView>> EnrichAsync(IReadOnlyList<CompanySearchProjection> companies,
        DirectoryAccess access, CancellationToken cancellationToken)
    {
        var ids = companies.Select(x => x.CompanyId).ToArray();
        var industries = await db.Industries.AsNoTracking().Where(x => ids.Contains(x.CompanyId))
            .OrderBy(x => x.IndustryName).ThenBy(x => x.IndustryId).ToListAsync(cancellationToken);
        var capabilities = await VisibleCapabilities(access).Where(x => ids.Contains(x.CompanyId))
            .OrderBy(x => x.Name).ThenBy(x => x.CapabilityId).ToListAsync(cancellationToken);
        return companies.Select(x => new CompanyView(x.CompanyId, x.DisplayName, x.Description, x.LogoObjectKey,
            industries.Where(i => i.CompanyId == x.CompanyId).Select(i => new IndustryView(i.IndustryId, i.IndustryName, i.IsPrimary)).ToArray(),
            capabilities.Where(c => c.CompanyId == x.CompanyId).Select(c => new CapabilityView(c.CapabilityId, c.Name, c.Description)).ToArray())).ToArray();
    }
}
