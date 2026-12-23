using BizConnect.B2BNetworking.Application.Features.BusinessNeeds.Queries.GetMyBusinessNeeds;
using BizConnect.B2BNetworking.Application.Features.BusinessNeeds.Queries.SearchBusinessNeeds;
using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Application.Features.Directory;
using BizConnect.B2BNetworking.Infrastructure.Persistence;
using BizConnect.B2BNetworking.Application.Features.BusinessNeeds;
using BizConnect.B2BNetworking.Domain.Entities;
using BizConnect.B2BNetworking.Domain.Rules;
using BizConnect.B2BNetworking.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.B2BNetworking.Infrastructure.Persistence.Stores;

public sealed class BusinessNeedStore(B2BNetworkingDbContext db, IClock clock,
    Application.Features.Networking.NetworkingOptions options) : IBusinessNeedStore
{
    public async Task<ProductCategory> SelectableCategoryAsync(Guid? id, CancellationToken ct)
    {
        ProductCategoryRules.RequireId(id);
        var category = await db.ProductCategories.Include(x => x.Parent).SingleOrDefaultAsync(x => x.ProductCategoryId == id, ct)
            ?? throw new RequestFailure(404, "PRODUCT_CATEGORY_NOT_FOUND");
        ProductCategoryRules.RequireSelectable(category); return category;
    }
    public Task<bool> IsCompanyActiveAsync(Guid companyId, CancellationToken ct) =>
        db.Companies.AsNoTracking().AnyAsync(x => x.CompanyId == companyId && x.Status == "ACTIVE", ct);
    public async Task<bool> AreScopesEligibleAsync(Guid companyId, IReadOnlyCollection<Guid> tenantIds, CancellationToken ct)
    {
        if (tenantIds.Count == 0) return false;
        var ids = tenantIds.Distinct().ToArray();
        var count = await db.Memberships.AsNoTracking().Where(x => x.CompanyId == companyId && x.Status == "ACTIVE" &&
            ids.Contains(x.TenantId)).Select(x => x.TenantId).Distinct().CountAsync(ct);
        return count == ids.Length;
    }
    public Task<BusinessNeed?> GetForMutationAsync(Guid companyId, Guid needId, CancellationToken ct) =>
        db.BusinessNeeds.Include(x => x.Scopes).Include(x => x.ProductCategory).ThenInclude(x => x!.Parent)
            .SingleOrDefaultAsync(x => x.CompanyId == companyId && x.BusinessNeedId == needId, ct);
    public async Task ValidateTradeReferencesAsync(BusinessNeedTradeDetails? trade, BusinessNeedTradeDetails? previous, CancellationToken ct)
    {
        if (trade?.UnitId is not { } id) return;
        var unit = await db.MeasurementUnits.SingleOrDefaultAsync(x => x.MeasurementUnitId == id, ct)
            ?? throw new RequestFailure(400, "MEASUREMENT_UNIT_NOT_FOUND");
        if (!unit.IsActive && previous?.UnitId != id) throw new RequestFailure(409, "MEASUREMENT_UNIT_INACTIVE");
        if (trade.PackContentUnitId is not { } content) return;
        var contentUnit = await db.MeasurementUnits.SingleOrDefaultAsync(x => x.MeasurementUnitId == content, ct)
            ?? throw new RequestFailure(400, "MEASUREMENT_UNIT_NOT_FOUND");
        if (!contentUnit.IsActive && previous?.PackContentUnitId != content) throw new RequestFailure(409, "MEASUREMENT_UNIT_INACTIVE");
        // Standard units (tấn, kg…) already convert; packaging is only for units such as thùng or bao.
        if (unit.BaseUnitId is not null || await db.MeasurementUnits.AnyAsync(x => x.BaseUnitId == id, ct))
            throw new RequestFailure(400, "NEED_PACKAGING_NOT_ALLOWED_FOR_STANDARD_UNIT");
    }
    public void Add(BusinessNeed need) => db.BusinessNeeds.Add(need);
    public void Remove(BusinessNeed need)
    {
        // Scopes reference the post with RESTRICT; a draft has nothing else attached.
        db.BusinessNeedScopes.RemoveRange(need.Scopes);
        db.BusinessNeeds.Remove(need);
    }
    public async Task<IReadOnlyList<Guid>> ActiveReferencesAsync(Guid companyId, Guid tenantId, CancellationToken ct) =>
        await db.BusinessNeeds.AsNoTracking().Where(x => x.CompanyId == companyId && x.Status == BusinessNeedStatus.ACTIVE
            && x.Scopes.Any(s => s.TenantId == tenantId)).Select(x => x.BusinessNeedId).ToArrayAsync(ct);

    public Task<PagedResult<BusinessNeedView>> GetMineAsync(GetMyBusinessNeedsQuery query, CancellationToken ct)
    {
        var needs = db.BusinessNeeds.AsNoTracking().Where(x => x.CompanyId == query.CompanyId);
        var now = clock.UtcNow;
        var status = Filtered<BusinessNeedStatus>(query.Status);
        if (status == BusinessNeedStatus.CLOSED) needs = needs.Where(x => x.Status == BusinessNeedStatus.CLOSED || (x.Status == BusinessNeedStatus.ACTIVE || x.Status == BusinessNeedStatus.PAUSED) && x.ExpiresAt <= now);
        else if (status is { } exact) needs = needs.Where(x => x.Status == exact && (x.Status == BusinessNeedStatus.DRAFT || x.ExpiresAt > now));
        needs = CategoryFilter(Filter(needs, query.Keyword, query.NeedType), query.ProductCategoryId);
        return PageAsync(needs, query.Page, query.PageSize, ct);
    }
    public async Task<BusinessNeedView?> GetOwnedAsync(Guid companyId, Guid needId, CancellationToken ct)
    {
        var need = await db.BusinessNeeds.AsNoTracking().Include(x => x.Scopes).Include(x => x.ProductCategory).ThenInclude(x => x!.Parent)
            .SingleOrDefaultAsync(x => x.CompanyId == companyId && x.BusinessNeedId == needId, ct);
        return need is null ? null : BusinessNeedView.From(need, clock.UtcNow);
    }

    private IQueryable<BusinessNeed> Discoverable(Guid tenantId, Guid callerCompanyId) =>
        DiscoverableInScopes(db, tenantId, callerCompanyId, clock.UtcNow);

    internal static IQueryable<BusinessNeed> DiscoverableInScopes(B2BNetworkingDbContext db, Guid? tenantId,
        Guid callerCompanyId, DateTimeOffset now)
    {
        var blocked = db.BlockedPartners(callerCompanyId);
        return db.BusinessNeeds.AsNoTracking().Where(x => !blocked.Contains(x.CompanyId) && x.Status == BusinessNeedStatus.ACTIVE && x.ExpiresAt > now &&
            db.Companies.Any(c => c.CompanyId == x.CompanyId && c.Status == "ACTIVE") &&
            db.Companies.Any(c => c.CompanyId == callerCompanyId && c.Status == "ACTIVE") &&
            x.Scopes.Any(s => (tenantId == null || s.TenantId == tenantId) &&
                db.Memberships.Any(m => m.CompanyId == x.CompanyId && m.TenantId == s.TenantId && m.Status == "ACTIVE") &&
                db.Memberships.Any(m => m.CompanyId == callerCompanyId && m.TenantId == s.TenantId && m.Status == "ACTIVE")));

    }

    public async Task<PagedResult<BusinessNeedView>> SearchAsync(SearchBusinessNeedsQuery query, Guid callerCompanyId,
        CancellationToken ct)
    {
        var needs = CategoryFilter(Filter(Discoverable(query.TenantId, callerCompanyId), query.Keyword, query.NeedType), query.ProductCategoryId);
        if (query.CompanyId is { } companyId) needs = needs.Where(x => x.CompanyId == companyId);
        var result = await PageAsync(needs, query.Page, query.PageSize, ct);
        var names = await NamesAsync(result.Items.Select(x => x.CompanyId), ct);
        return result with { Items = result.Items.Select(x => x with { CompanyName = names.GetValueOrDefault(x.CompanyId) }).ToArray() };
    }
    public async Task<BusinessNeedView?> GetDiscoverableAsync(Guid tenantId, Guid needId, Guid callerCompanyId,
        CancellationToken ct)
    {
        var need = await Discoverable(tenantId, callerCompanyId).Include(x => x.Scopes).Include(x => x.ProductCategory).ThenInclude(x => x!.Parent)
            .SingleOrDefaultAsync(x => x.BusinessNeedId == needId, ct);
        if (need is null) return null;
        var names = await NamesAsync([need.CompanyId], ct);
        var view = BusinessNeedView.From(need, clock.UtcNow) with { CompanyName = names.GetValueOrDefault(need.CompanyId) };
        if (need.CompanyId == callerCompanyId) return view;
        var summaries = await db.ConnectionSummariesAsync(callerCompanyId, [need.CompanyId],
            options.RetryCooldownSeconds, clock.UtcNow, ct);
        return view with { Connection = summaries.GetValueOrDefault(need.CompanyId) };
    }
    private Task<Dictionary<Guid, string>> NamesAsync(IEnumerable<Guid> companies, CancellationToken ct)
    {
        var ids = companies.Distinct().ToArray();
        return db.Companies.AsNoTracking().Where(x => ids.Contains(x.CompanyId)).ToDictionaryAsync(x => x.CompanyId, x => x.DisplayName, ct);
    }
    internal static IQueryable<BusinessNeed> CategoryFilter(IQueryable<BusinessNeed> query, Guid? categoryId) =>
        categoryId is { } id ? query.Where(x => x.ProductCategoryId == id || x.ProductCategory != null && x.ProductCategory.ParentId == id) : query;

    private static T? Filtered<T>(string? value) where T : struct, Enum =>
        value is null ? null : DomainEnum.TryParse<T>(value, out var parsed) ? parsed : throw new ArgumentException("Unvalidated filter.", nameof(value));

    private static IQueryable<BusinessNeed> Filter(IQueryable<BusinessNeed> query, string? keyword, string? needType)
    {
        if (Filtered<NeedType>(needType) is { } type) query = query.Where(x => x.NeedType == type);
        if (!string.IsNullOrWhiteSpace(keyword))
        {
            var term = AccentSearch.Term(keyword);
            query = query.Where(x => B2BNetworkingDbContext.Translate(x.Title, AccentSearch.Accents, AccentSearch.Plain).ToLower().Contains(term) ||
                B2BNetworkingDbContext.Translate(x.Description, AccentSearch.Accents, AccentSearch.Plain).ToLower().Contains(term));
        }
        return query;
    }
    private async Task<PagedResult<BusinessNeedView>> PageAsync(IQueryable<BusinessNeed> query, int page, int pageSize, CancellationToken ct)
    {
        var count = await query.CountAsync(ct);
        var needs = await query.OrderByDescending(x => x.CreatedAt).ThenBy(x => x.BusinessNeedId)
            .Skip(new Pagination(page, pageSize).Offset).Take(pageSize).Include(x => x.Scopes)
            .Include(x => x.ProductCategory).ThenInclude(x => x!.Parent).ToListAsync(ct);
        return new(needs.Select(x => BusinessNeedView.From(x, clock.UtcNow)).ToArray(), page, pageSize, count);
    }
}
