using BizConnect.B2BNetworking.Application;
using BizConnect.B2BNetworking.Application.BusinessNeeds;
using BizConnect.B2BNetworking.Domain;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.B2BNetworking.Infrastructure.Persistence;

public sealed class BusinessNeedRepository(B2BNetworkingDbContext db) : IBusinessNeedRepository
{
    public Task<bool> IsCompanyActiveAsync(Guid companyId, CancellationToken ct) =>
        db.Companies.AsNoTracking().AnyAsync(x => x.CompanyId == companyId && x.Status == "ACTIVE", ct);
    public async Task<bool> AreScopesEligibleAsync(Guid companyId, IReadOnlyCollection<Guid> tenantIds, CancellationToken ct)
    {
        if (tenantIds.Count == 0) return true;
        var ids = tenantIds.Distinct().ToArray();
        var count = await db.Memberships.AsNoTracking().Where(x => x.CompanyId == companyId && x.Status == "ACTIVE" &&
            ids.Contains(x.TenantId)).Select(x => x.TenantId).Distinct().CountAsync(ct);
        return count == ids.Length;
    }
    public Task<BusinessNeed?> GetForMutationAsync(Guid companyId, Guid needId, CancellationToken ct) =>
        db.BusinessNeeds.Include(x => x.Scopes).SingleOrDefaultAsync(x => x.CompanyId == companyId && x.BusinessNeedId == needId, ct);
    public void Add(BusinessNeed need) => db.BusinessNeeds.Add(need);
    public async Task<IReadOnlyList<Guid>> ActiveReferencesAsync(Guid companyId, Guid tenantId, CancellationToken ct) =>
        await db.BusinessNeeds.AsNoTracking().Where(x => x.CompanyId == companyId && x.Status == "ACTIVE"
            && x.Scopes.Any(s => s.TenantId == tenantId)).Select(x => x.BusinessNeedId).ToArrayAsync(ct);

    public Task<PagedResult<BusinessNeedView>> GetMineAsync(GetMyBusinessNeedsQuery query, CancellationToken ct)
    {
        var needs = db.BusinessNeeds.AsNoTracking().Where(x => x.CompanyId == query.CompanyId);
        if (query.Status is not null) needs = needs.Where(x => x.Status == query.Status);
        needs = Filter(needs, query.Keyword, query.NeedType);
        return PageAsync(needs, query.Page, query.PageSize, ct);
    }
    public async Task<BusinessNeedView?> GetOwnedAsync(Guid companyId, Guid needId, CancellationToken ct)
    {
        var need = await db.BusinessNeeds.AsNoTracking().Include(x => x.Scopes)
            .SingleOrDefaultAsync(x => x.CompanyId == companyId && x.BusinessNeedId == needId, ct);
        return need is null ? null : BusinessNeedView.From(need);
    }

    private IQueryable<BusinessNeed> Discoverable(Guid tenantId, Guid callerCompanyId, DateTimeOffset now) =>
        DiscoverableInScopes(db, tenantId, callerCompanyId, now);

    internal static IQueryable<BusinessNeed> DiscoverableInScopes(B2BNetworkingDbContext db, Guid? tenantId,
        Guid callerCompanyId, DateTimeOffset now) =>
        db.BusinessNeeds.AsNoTracking().Where(x => x.Status == "ACTIVE" &&
            (x.Visibility == "ASSOCIATION_SCOPED" || x.Visibility == "CROSS_ASSOCIATION_OPT_IN" || x.Visibility == "PUBLIC") &&
            (x.ValidFrom == null || x.ValidFrom <= now) && (x.ValidUntil == null || now < x.ValidUntil) &&
            db.Companies.Any(c => c.CompanyId == x.CompanyId && c.Status == "ACTIVE") &&
            db.Companies.Any(c => c.CompanyId == callerCompanyId && c.Status == "ACTIVE") &&
            (x.Visibility == "PUBLIC" ||
             x.Visibility == "CROSS_ASSOCIATION_OPT_IN" && x.Scopes.Any(s => db.Memberships.Any(m => m.CompanyId == x.CompanyId && m.TenantId == s.TenantId && m.Status == "ACTIVE")) ||
             x.Visibility == "ASSOCIATION_SCOPED" && x.Scopes.Any(s => (tenantId == null || s.TenantId == tenantId) &&
                db.Memberships.Any(m => m.CompanyId == x.CompanyId && m.TenantId == s.TenantId && m.Status == "ACTIVE") &&
                db.Memberships.Any(m => m.CompanyId == callerCompanyId && m.TenantId == s.TenantId && m.Status == "ACTIVE"))));

    public Task<PagedResult<BusinessNeedView>> SearchAsync(SearchBusinessNeedsQuery query, Guid callerCompanyId,
        DateTimeOffset now, CancellationToken ct)
    {
        var needs = Filter(Discoverable(query.TenantId, callerCompanyId, now), query.Keyword, query.NeedType);
        if (query.CompanyId is { } companyId) needs = needs.Where(x => x.CompanyId == companyId);
        return PageAsync(needs, query.Page, query.PageSize, ct);
    }
    public async Task<BusinessNeedView?> GetDiscoverableAsync(Guid tenantId, Guid needId, Guid callerCompanyId,
        DateTimeOffset now, CancellationToken ct)
    {
        var need = await Discoverable(tenantId, callerCompanyId, now).Include(x => x.Scopes)
            .SingleOrDefaultAsync(x => x.BusinessNeedId == needId, ct);
        return need is null ? null : BusinessNeedView.From(need);
    }
    private static IQueryable<BusinessNeed> Filter(IQueryable<BusinessNeed> query, string? keyword, string? needType)
    {
        if (needType is not null) query = query.Where(x => x.NeedType == needType);
        if (!string.IsNullOrWhiteSpace(keyword))
        {
            var term = keyword.Trim().ToLowerInvariant();
            query = query.Where(x => x.Title.ToLower().Contains(term) || x.Description.ToLower().Contains(term));
        }
        return query;
    }
    private static async Task<PagedResult<BusinessNeedView>> PageAsync(IQueryable<BusinessNeed> query, int page, int pageSize, CancellationToken ct)
    {
        var count = await query.CountAsync(ct);
        var needs = await query.OrderByDescending(x => x.CreatedAt).ThenBy(x => x.BusinessNeedId)
            .Skip(new Pagination(page, pageSize).Offset).Take(pageSize).Include(x => x.Scopes).ToListAsync(ct);
        return new(needs.Select(BusinessNeedView.From).ToArray(), page, pageSize, count);
    }
}
