using System.Data;
using BizConnect.B2BNetworking.Application.Features.Insights;
using BizConnect.B2BNetworking.Application.Features.Insights.Queries.GetMemberTradeOpportunities;
using BizConnect.B2BNetworking.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.B2BNetworking.Infrastructure.Persistence.Stores;

// Only what members already see on the association's board: no messages, prices, contacts or connection details.
public sealed class MemberTradeOpportunityReader(B2BNetworkingDbContext db) : IMemberTradeOpportunityReader
{
    public async Task<MemberTradeOpportunities> ReadAsync(GetMemberTradeOpportunitiesQuery r, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        var now = await db.Database.SqlQueryRaw<DateTimeOffset>("SELECT transaction_timestamp() AS \"Value\"").SingleAsync(ct);
        var (tenant, company) = (r.Tenant, r.Company);
        var open = db.BusinessNeeds.AsNoTracking().Where(x => x.Status == BusinessNeedStatus.ACTIVE && (x.ExpiresAt == null || x.ExpiresAt > now)
            && x.Scopes.Any(s => s.TenantId == tenant));
        var own = await open.CountAsync(x => x.CompanyId == company, ct);
        var industries = await db.Industries.AsNoTracking().Where(x => x.CompanyId == company).Select(x => x.IndustryId).Distinct().ToArrayAsync(ct);
        var peers = industries.Length == 0 ? [] : await open
            .Where(x => x.CompanyId != company && db.Industries.Any(i => i.CompanyId == x.CompanyId && industries.Contains(i.IndustryId)))
            .OrderByDescending(x => x.PublishedAt).Take(GetMemberTradeOpportunitiesQuery.Take)
            .Select(x => new PeerNeed(x.BusinessNeedId, x.Title, x.NeedType.ToString(),
                db.Companies.Where(c => c.CompanyId == x.CompanyId).Select(c => c.DisplayName).FirstOrDefault(),
                db.Industries.Where(i => i.CompanyId == x.CompanyId && industries.Contains(i.IndustryId)).OrderBy(i => i.IndustryName).Select(i => i.IndustryName).First(),
                x.PublishedAt))
            .ToListAsync(ct);
        await tx.CommitAsync(ct);
        return new(tenant, company, now, own, peers);
    }
}
