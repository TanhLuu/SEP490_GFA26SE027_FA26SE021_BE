using BizConnect.B2BNetworking.Application.Matching;
using BizConnect.B2BNetworking.Domain;
using Microsoft.EntityFrameworkCore;
namespace BizConnect.B2BNetworking.Infrastructure.Persistence;

public sealed class MatchingContextRepository(B2BNetworkingDbContext db) : IMatchingContextRepository
{
    public Task<BusinessNeed?> NeedAsync(Guid company, Guid id, CancellationToken ct) => db.BusinessNeeds.AsNoTracking()
        .Include(x => x.Scopes).SingleOrDefaultAsync(x => x.CompanyId == company && x.BusinessNeedId == id, ct);
    public Task<TradeOpportunity?> OpportunityAsync(Guid tenant, Guid id, CancellationToken ct) => db.TradeOpportunities.AsNoTracking()
        .Include(x => x.Requirements).SingleOrDefaultAsync(x => x.TenantId == tenant && x.TradeOpportunityId == id, ct);
    public Task<bool> EligibleAsync(Guid tenant, Guid company, CancellationToken ct) => db.Companies.AsNoTracking().AnyAsync(x =>
        x.CompanyId == company && x.Status == "ACTIVE" && db.Memberships.Any(m => m.TenantId == tenant && m.CompanyId == company && m.Status == "ACTIVE"), ct);
    public async Task<IReadOnlyList<MatchingCompany>> CandidatesAsync(Guid tenant, Guid? requester, MatchingLimits limits,
        IReadOnlyCollection<Guid>? restrictTo, CancellationToken ct)
    {
        var query = db.Companies.AsNoTracking().Where(x => x.Status == "ACTIVE" &&
            (x.ProfileVisibility == "PUBLIC" || x.ProfileVisibility == "MEMBERS_ONLY") &&
            db.Memberships.Any(m => m.CompanyId == x.CompanyId && m.TenantId == tenant && m.Status == "ACTIVE"));
        if (requester is { } company)
            query = query.Where(x => x.CompanyId != company && !db.Connections.Any(c => c.Status == "BLOCKED" &&
                (c.CompanyAId == company && c.CompanyBId == x.CompanyId || c.CompanyBId == company && c.CompanyAId == x.CompanyId)));
        if (restrictTo is not null) query = query.Where(x => restrictTo.Contains(x.CompanyId));
        var companies = await query.OrderBy(x => x.CompanyId).Take(limits.MaxCandidates)
            .Select(x => new { x.CompanyId, x.DisplayName, x.Description, x.SourceVersion }).ToListAsync(ct);
        var result = new List<MatchingCompany>();
        // Every enrichment query is bounded; no private graph/table enters this repository.
        foreach (var item in companies)
        {
            var industries = await db.Industries.AsNoTracking().Where(x => x.CompanyId == item.CompanyId)
                .OrderBy(x => x.IndustryId).Take(limits.MaxIndustriesPerCompany)
                .Select(x => new MatchingIndustry(x.IndustryId, x.IndustryName, x.IsPrimary)).ToListAsync(ct);
            var capabilities = await db.Capabilities.AsNoTracking().Where(x => x.CompanyId == item.CompanyId &&
                x.Status == "ACTIVE" && (x.VisibilityLevel == "PUBLIC" || x.VisibilityLevel == "MEMBERS_ONLY"))
                .OrderBy(x => x.CapabilityId).Take(limits.MaxCapabilitiesPerCompany)
                .Select(x => new MatchingCapability(x.CapabilityId, x.Name, x.Description)).ToListAsync(ct);
            result.Add(new(item.CompanyId, limits.Text(item.DisplayName), limits.Text(item.Description), item.SourceVersion,
                industries.Select(x => x with { IndustryName = limits.Text(x.IndustryName) }).ToArray(),
                capabilities.Select(x => x with { Name = limits.Text(x.Name), Description = limits.Text(x.Description) }).ToArray()));
        }
        return result;
    }
}

