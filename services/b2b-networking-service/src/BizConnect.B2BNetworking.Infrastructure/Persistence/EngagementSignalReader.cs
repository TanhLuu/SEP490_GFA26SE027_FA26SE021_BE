using System.Data;
using BizConnect.B2BNetworking.Application.Insights;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.B2BNetworking.Infrastructure.Persistence;

// Counts only; no message text, partner names or meeting details leave this service.
public sealed class EngagementSignalReader(B2BNetworkingDbContext db) : IEngagementSignalReader
{
    public async Task<EngagementSignals> ReadAsync(ReadEngagementSignals request, CancellationToken ct)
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
        await tx.CommitAsync(ct);
        // Membership benefits are authoritative in Company, never inferred from a zero count here.
        return new(request.Tenant, request.Company, request.Start, request.End, captured, signals);
    }
}
