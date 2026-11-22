using BizConnect.B2BNetworking.Application.Features.Directory.Queries.SearchCompanies;
using BizConnect.B2BNetworking.Application.Features.Directory;
using BizConnect.B2BNetworking.Infrastructure.Persistence;
using BizConnect.B2BNetworking.Application.Features.Networking;
using BizConnect.B2BNetworking.Domain.Entities;
using BizConnect.B2BNetworking.Domain.Rules;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.B2BNetworking.Infrastructure.Persistence.Stores;

public sealed class CompanyDirectoryStore(B2BNetworkingDbContext db) : ICompanyDirectoryStore
{
    public Task<bool> HasEligibleMembershipAsync(Guid tenantId, Guid companyId, CancellationToken cancellationToken) =>
        db.Memberships.AsNoTracking().AnyAsync(x => x.TenantId == tenantId && x.CompanyId == companyId &&
            x.Status == "ACTIVE" && db.Companies.Any(c => c.CompanyId == companyId && c.Status == "ACTIVE"), cancellationToken);
    private IQueryable<CompanySearchProjection> Visible(DirectoryAccess access) =>
        db.Companies.AsNoTracking().Where(x => x.Status == "ACTIVE" &&
            db.Memberships.Any(m => m.TenantId == access.TenantId && m.CompanyId == x.CompanyId && m.Status == "ACTIVE"));
    public async Task<PagedResult<CompanyView>> SearchAsync(SearchCompaniesQuery query, DirectoryAccess access,
        CancellationToken cancellationToken)
    {
        var companies = Visible(access).Where(x => x.CompanyId != access.CompanyId);
        if (!string.IsNullOrWhiteSpace(query.Keyword))
        {
            var keyword = query.Keyword.Trim().ToLowerInvariant();
            companies = companies.Where(x => x.DisplayName.ToLower().Contains(keyword) ||
                x.Description != null && x.Description.ToLower().Contains(keyword) ||
                db.Industries.Any(i => i.CompanyId == x.CompanyId && i.IndustryName.ToLower().Contains(keyword)));
        }
        if (query.IndustryId is { } industryId)
            companies = companies.Where(x => db.Industries.Any(i => i.CompanyId == x.CompanyId && i.IndustryId == industryId));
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
        var connections = access.CompanyId is { } own
            ? await db.Connections.AsNoTracking().Where(c =>
                c.CompanyAId == own && ids.Contains(c.CompanyBId) || c.CompanyBId == own && ids.Contains(c.CompanyAId)).ToListAsync(cancellationToken)
            : [];
        return companies.Select(x => new CompanyView(x.CompanyId, x.DisplayName, x.Description, x.LogoObjectKey,
            industries.Where(i => i.CompanyId == x.CompanyId).Select(i => new IndustryView(i.IndustryId, i.IndustryName)).ToArray(),
            connections.Where(c => c.CompanyAId == x.CompanyId || c.CompanyBId == x.CompanyId)
                .Select(c => new CompanyConnectionView(c.ConnectionId, ConnectionPrivacy.Status(c.Status.ToString(), c.BlockedByCompanyId, access.CompanyId!.Value), c.RequestedByCompanyId != access.CompanyId)).SingleOrDefault())).ToArray();
    }
}
