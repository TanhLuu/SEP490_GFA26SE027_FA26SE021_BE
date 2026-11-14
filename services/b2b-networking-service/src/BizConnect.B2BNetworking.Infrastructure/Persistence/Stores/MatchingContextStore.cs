using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Infrastructure.Persistence;
using BizConnect.B2BNetworking.Application.Features.Matching;
using BizConnect.B2BNetworking.Domain.Entities;
using BizConnect.B2BNetworking.Domain.Rules;
using BizConnect.B2BNetworking.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.B2BNetworking.Infrastructure.Persistence.Stores;

public sealed class MatchingContextStore(B2BNetworkingDbContext db, Application.Common.IClock clock) : IMatchingContextStore
{
    private const int EnrichmentBatch = 500;

    public Task<BusinessNeed?> NeedAsync(Guid company, Guid id, CancellationToken ct) => db.BusinessNeeds.AsNoTracking()
        .Include(x => x.Scopes).Include(x => x.Unit).Include(x => x.ProductCategory).ThenInclude(x => x!.Parent).SingleOrDefaultAsync(x => x.CompanyId == company && x.BusinessNeedId == id, ct);
    public Task<BusinessNeed?> NeedByIdAsync(Guid id, CancellationToken ct) => db.BusinessNeeds.AsNoTracking()
        .Include(x => x.Scopes).Include(x => x.Unit).Include(x => x.ProductCategory).ThenInclude(x => x!.Parent).SingleOrDefaultAsync(x => x.BusinessNeedId == id, ct);
    public Task<bool> EligibleAsync(Guid tenant, Guid company, CancellationToken ct) => db.Companies.AsNoTracking().AnyAsync(x =>
        x.CompanyId == company && x.Status == "ACTIVE" && db.Memberships.Any(m => m.TenantId == tenant && m.CompanyId == company && m.Status == "ACTIVE"), ct);

    public async Task<IReadOnlyList<MatchingCompany>> TenantCandidatesAsync(Guid tenant, MatchingLimits limits,
        IReadOnlyCollection<Guid>? restrictTo, CancellationToken ct)
    {
        var query = db.Companies.AsNoTracking().Where(x => x.Status == "ACTIVE" &&
            db.Memberships.Any(m => m.CompanyId == x.CompanyId && m.TenantId == tenant && m.Status == "ACTIVE"));
        if (restrictTo is not null) query = query.Where(x => restrictTo.Contains(x.CompanyId));
        var companies = await query.OrderBy(x => x.CompanyId).Take(limits.MaxCandidates)
            .Select(x => new { x.CompanyId, x.DisplayName, x.Description, x.SourceVersion }).ToListAsync(ct);
        // Enrichment is batched (no per-company round trip); no private graph/table enters this repository.
        var industries = new Dictionary<Guid, List<MatchingIndustry>>();
        var posts = new Dictionary<Guid, List<MatchingPost>>();
        var now = clock.UtcNow;
        foreach (var batch in companies.Select(x => x.CompanyId).Chunk(EnrichmentBatch))
        {
            foreach (var row in await db.Industries.AsNoTracking().Where(x => batch.Contains(x.CompanyId))
                .Select(x => new { x.CompanyId, x.IndustryId, x.IndustryName }).ToListAsync(ct))
                (industries.TryGetValue(row.CompanyId, out var list) ? list : industries[row.CompanyId] = [])
                    .Add(new(row.IndustryId, limits.Text(row.IndustryName)));
            foreach (var row in await db.BusinessNeeds.AsNoTracking().Include(x => x.Unit).Include(x => x.PackContentUnit)
                .Include(x => x.ProductCategory).ThenInclude(x => x!.Parent).Where(x => batch.Contains(x.CompanyId) &&
                    x.Status == BusinessNeedStatus.ACTIVE && x.ExpiresAt > now && (x.NeedType == NeedType.BUY || x.NeedType == NeedType.SELL) &&
                    // A post whose delivery window has ended can no longer be fulfilled, even while it is still displayed.
                    (x.RequiredUntil == null || x.RequiredUntil > now) &&
                            x.Scopes.Any(scope => scope.TenantId == tenant))
                .OrderBy(x => x.BusinessNeedId)
                .ToListAsync(ct))
                (posts.TryGetValue(row.CompanyId, out var list) ? list : posts[row.CompanyId] = [])
                    .Add(new(row.BusinessNeedId, row.NeedType.ToString(), row.Title, MatchingText.Limit(row.Description, 4000), row.Trade(), row.Unit?.Name, row.Version,
                        row.PackContentUnit?.Name, row.ProductCategory?.Code, row.ProductCategory?.Name,
                        row.ProductCategory?.Parent?.Name, row.ProductCategory?.Parent?.Code));
        }
        return companies.Select(x => new MatchingCompany(x.CompanyId, limits.Text(x.DisplayName), limits.Text(x.Description), x.SourceVersion,
            (industries.GetValueOrDefault(x.CompanyId) ?? []).OrderBy(i => i.IndustryId).Take(limits.MaxIndustriesPerCompany).ToArray(),
            (posts.GetValueOrDefault(x.CompanyId) ?? []).ToArray()))
            .ToArray();
    }

    public async Task<IReadOnlySet<Guid>> ExcludedForNeedAsync(Guid owner, Guid need, CancellationToken ct)
    {
        var blocked = await db.Connections.AsNoTracking().Where(c => c.Status == ConnectionStatus.BLOCKED && (c.CompanyAId == owner || c.CompanyBId == owner))
            .Select(c => c.CompanyAId == owner ? c.CompanyBId : c.CompanyAId).ToListAsync(ct);
        var dismissed = await db.NeedRecommendationFeedback.AsNoTracking().Where(x => x.BusinessNeedId == need && x.DismissedAt != null)
            .Select(x => x.RecommendedCompanyId).ToListAsync(ct);
        return blocked.Concat(dismissed).Append(owner).ToHashSet();
    }

    public async Task<IReadOnlyDictionary<Guid, MatchingUnit>> UnitsAsync(CancellationToken ct) =>
        await db.MeasurementUnits.AsNoTracking()
            .Select(x => new MatchingUnit(x.MeasurementUnitId, x.Name, x.BaseUnitId, x.FactorToBase))
            .ToDictionaryAsync(x => x.UnitId, ct);
}
