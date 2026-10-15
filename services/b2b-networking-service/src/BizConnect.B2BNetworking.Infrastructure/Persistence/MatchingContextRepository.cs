using BizConnect.B2BNetworking.Application.Matching;
using BizConnect.B2BNetworking.Domain;
using Microsoft.EntityFrameworkCore;
namespace BizConnect.B2BNetworking.Infrastructure.Persistence;

public sealed class MatchingContextRepository(B2BNetworkingDbContext db) : IMatchingContextRepository
{
    private const int EnrichmentBatch = 500;

    public Task<BusinessNeed?> NeedAsync(Guid company, Guid id, CancellationToken ct) => db.BusinessNeeds.AsNoTracking()
        .Include(x => x.Scopes).SingleOrDefaultAsync(x => x.CompanyId == company && x.BusinessNeedId == id, ct);
    public Task<BusinessNeed?> NeedByIdAsync(Guid id, CancellationToken ct) => db.BusinessNeeds.AsNoTracking()
        .Include(x => x.Scopes).SingleOrDefaultAsync(x => x.BusinessNeedId == id, ct);
    public Task<bool> EligibleAsync(Guid tenant, Guid company, CancellationToken ct) => db.Companies.AsNoTracking().AnyAsync(x =>
        x.CompanyId == company && x.Status == "ACTIVE" && db.Memberships.Any(m => m.TenantId == tenant && m.CompanyId == company && m.Status == "ACTIVE"), ct);

    public async Task<IReadOnlyList<MatchingCompany>> TenantCandidatesAsync(Guid tenant, MatchingLimits limits,
        IReadOnlyCollection<Guid>? restrictTo, CancellationToken ct)
    {
        var query = db.Companies.AsNoTracking().Where(x => x.Status == "ACTIVE" &&
            (x.ProfileVisibility == "PUBLIC" || x.ProfileVisibility == "MEMBERS_ONLY") &&
            db.Memberships.Any(m => m.CompanyId == x.CompanyId && m.TenantId == tenant && m.Status == "ACTIVE"));
        if (restrictTo is not null) query = query.Where(x => restrictTo.Contains(x.CompanyId));
        var companies = await query.OrderBy(x => x.CompanyId).Take(limits.MaxCandidates)
            .Select(x => new { x.CompanyId, x.DisplayName, x.Description, x.SourceVersion }).ToListAsync(ct);
        // Enrichment is batched (no per-company round trip); no private graph/table enters this repository.
        var industries = new Dictionary<Guid, List<MatchingIndustry>>();
        var capabilities = new Dictionary<Guid, List<MatchingCapability>>();
        var posts = new Dictionary<Guid, List<MatchingPost>>();
        var now = DateTimeOffset.UtcNow;
        foreach (var batch in companies.Select(x => x.CompanyId).Chunk(EnrichmentBatch))
        {
            foreach (var row in await db.Industries.AsNoTracking().Where(x => batch.Contains(x.CompanyId))
                .Select(x => new { x.CompanyId, x.IndustryId, x.IndustryName, x.IsPrimary }).ToListAsync(ct))
                (industries.TryGetValue(row.CompanyId, out var list) ? list : industries[row.CompanyId] = [])
                    .Add(new(row.IndustryId, limits.Text(row.IndustryName), row.IsPrimary));
            foreach (var row in await db.Capabilities.AsNoTracking().Where(x => batch.Contains(x.CompanyId) &&
                    x.Status == "ACTIVE" && (x.VisibilityLevel == "PUBLIC" || x.VisibilityLevel == "MEMBERS_ONLY"))
                .Select(x => new { x.CompanyId, x.CapabilityId, x.Name, x.Description }).ToListAsync(ct))
                (capabilities.TryGetValue(row.CompanyId, out var list) ? list : capabilities[row.CompanyId] = [])
                    .Add(new(row.CapabilityId, limits.Text(row.Name), limits.Text(row.Description)));
            foreach (var row in await db.BusinessNeeds.AsNoTracking().Where(x => batch.Contains(x.CompanyId) &&
                    x.Status == "ACTIVE" && (x.NeedType == "BUY" || x.NeedType == "SELL") &&
                    (x.ValidFrom == null || x.ValidFrom <= now) && (x.ValidUntil == null || now < x.ValidUntil) &&
                    (x.Visibility == "PUBLIC" || x.Scopes.Any(scope => scope.TenantId == tenant) &&
                        (x.Visibility == "ASSOCIATION_SCOPED" || x.Visibility == "CROSS_ASSOCIATION_OPT_IN")))
                .OrderBy(x => x.BusinessNeedId)
                .Select(x => new { x.CompanyId, x.BusinessNeedId, x.NeedType, x.Title, x.Description }).ToListAsync(ct))
                (posts.TryGetValue(row.CompanyId, out var list) ? list : posts[row.CompanyId] = [])
                    .Add(new(row.BusinessNeedId, row.NeedType, limits.Text(row.Title), limits.Text(row.Description)));
        }
        return companies.Select(x => new MatchingCompany(x.CompanyId, limits.Text(x.DisplayName), limits.Text(x.Description), x.SourceVersion,
            (industries.GetValueOrDefault(x.CompanyId) ?? []).OrderBy(i => i.IndustryId).Take(limits.MaxIndustriesPerCompany).ToArray(),
            (capabilities.GetValueOrDefault(x.CompanyId) ?? []).OrderBy(c => c.CapabilityId).Take(limits.MaxCapabilitiesPerCompany).ToArray(),
            (posts.GetValueOrDefault(x.CompanyId) ?? []).ToArray()))
            .ToArray();
    }

    public async Task<IReadOnlySet<Guid>> ExcludedForNeedAsync(Guid owner, Guid need, CancellationToken ct)
    {
        var blocked = await db.Connections.AsNoTracking().Where(c => c.Status == "BLOCKED" && (c.CompanyAId == owner || c.CompanyBId == owner))
            .Select(c => c.CompanyAId == owner ? c.CompanyBId : c.CompanyAId).ToListAsync(ct);
        var dismissed = await db.NeedRecommendationFeedback.AsNoTracking().Where(x => x.BusinessNeedId == need && x.DismissedAt != null)
            .Select(x => x.RecommendedCompanyId).ToListAsync(ct);
        return blocked.Concat(dismissed).Append(owner).ToHashSet();
    }
}
