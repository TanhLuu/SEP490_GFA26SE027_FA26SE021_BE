using BizConnect.B2BNetworking.Application.Features.Directory;
using BizConnect.B2BNetworking.Application.Features.Networking;
using BizConnect.B2BNetworking.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using BizConnect.B2BNetworking.Domain.Enums;

namespace BizConnect.B2BNetworking.Infrastructure.Persistence.Stores;

internal static class DiscoveryAccess
{
    internal static IQueryable<Guid> BlockedPartners(this B2BNetworkingDbContext db, Guid company) =>
        db.Connections.Where(c => c.Status == ConnectionStatus.BLOCKED &&
                (c.CompanyAId == company || c.CompanyBId == company))
            .Select(c => c.CompanyAId == company ? c.CompanyBId : c.CompanyAId);

    internal static async Task<Dictionary<Guid, CompanyConnectionView>> ConnectionSummariesAsync(
        this B2BNetworkingDbContext db, Guid? viewer, Guid[] ids, Guid? account,
        int cooldownSeconds, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var connections = viewer is { } own
            ? await db.Connections.AsNoTracking().Where(c =>
                c.CompanyAId == own && ids.Contains(c.CompanyBId) || c.CompanyBId == own && ids.Contains(c.CompanyAId)).ToListAsync(cancellationToken)
            : [];
        var recent = connections.Where(c => c.Status == ConnectionStatus.CLOSED &&
            c.ClosedAt?.AddSeconds(cooldownSeconds) > now).Select(c => c.ConnectionId).ToArray();
        HashSet<Guid> waived = recent.Length == 0 ? [] : await NetworkingStore.UnblockedByAsync(db, recent, account, cancellationToken);
        DateTimeOffset? RetryAt(Connection c)
        {
            if (c.Status is not (ConnectionStatus.CANCELLED or ConnectionStatus.DECLINED or ConnectionStatus.CLOSED)
                || waived.Contains(c.ConnectionId)) return null;
            var next = c.ClosedAt?.AddSeconds(cooldownSeconds);
            return next > now ? next : null;
        }
        return connections.ToDictionary(c => c.CompanyAId == viewer ? c.CompanyBId : c.CompanyAId,
            c => new CompanyConnectionView(c.ConnectionId,
                ConnectionPrivacy.Status(c.Status.ToString(), c.BlockedByCompanyId, viewer!.Value),
                c.RequestedByCompanyId != viewer, RetryAt(c), c.Version));
    }
}
