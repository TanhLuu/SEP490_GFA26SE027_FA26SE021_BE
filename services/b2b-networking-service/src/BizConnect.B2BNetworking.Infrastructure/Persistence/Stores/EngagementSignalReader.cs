using BizConnect.B2BNetworking.Application.Features.Insights.Queries.GetEngagementSignals;
using BizConnect.B2BNetworking.Application.Features.Insights;
using BizConnect.B2BNetworking.Infrastructure.Persistence;
using BizConnect.B2BNetworking.Domain.Rules;
using BizConnect.B2BNetworking.Domain.Enums;
using System.Data;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.B2BNetworking.Infrastructure.Persistence.Stores;

// Counts only; no message text, partner names or meeting details leave this service.
public sealed class EngagementSignalReader(B2BNetworkingDbContext db) : IEngagementSignalReader
{
    public async Task<EngagementSignals> ReadAsync(GetEngagementSignalsQuery request, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        var captured = await db.Database.SqlQueryRaw<DateTimeOffset>("SELECT transaction_timestamp() AS \"Value\"").SingleAsync(ct);
        var signals = new Dictionary<string, decimal>(StringComparer.Ordinal)
        {
            ["B2B_POSTS_PUBLISHED"] = await EngagementSignalQueries.PublishedPosts(db.BusinessNeeds.AsNoTracking(),
                request.Tenant, request.Company, request.Start, request.End).CountAsync(ct),
            ["B2B_CONNECTIONS_MADE"] = await EngagementSignalQueries.AcceptedConnections(db.Connections.AsNoTracking(),
                db.ConnectionContexts.AsNoTracking(), request.Tenant, request.Company, request.Start, request.End).CountAsync(ct)
        };
        var name = await db.Companies.AsNoTracking().Where(x => x.CompanyId == request.Company)
            .Select(x => x.DisplayName).SingleOrDefaultAsync(ct);
        var industries = await db.Industries.AsNoTracking().Where(x => x.CompanyId == request.Company)
            .Select(x => x.IndustryName).Distinct().OrderBy(x => x).Take(20).ToArrayAsync(ct);
        var activeSellPosts = await db.BusinessNeeds.AsNoTracking().CountAsync(x => x.CompanyId == request.Company
            && x.NeedType == NeedType.SELL && x.Status == BusinessNeedStatus.ACTIVE && (x.ExpiresAt == null || x.ExpiresAt > captured)
            && x.Scopes.Any(s => s.TenantId == request.Tenant), ct);
        await tx.CommitAsync(ct);
        // Membership benefits are authoritative in Company, never inferred from a zero count here.
        return new(request.Tenant, request.Company, request.Start, request.End, captured, signals,
            Context: new(name, industries, activeSellPosts));
    }
}
