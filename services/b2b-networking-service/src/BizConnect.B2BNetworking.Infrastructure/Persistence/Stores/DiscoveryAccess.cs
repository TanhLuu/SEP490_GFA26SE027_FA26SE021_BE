using BizConnect.B2BNetworking.Domain.Enums;
using BizConnect.B2BNetworking.Application.Features.Directory;
using BizConnect.B2BNetworking.Application.Features.Networking;
using BizConnect.B2BNetworking.Domain.Entities;
using BizConnect.B2BNetworking.Domain.Rules;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.B2BNetworking.Infrastructure.Persistence.Stores;

internal static class DiscoveryAccess
{
    internal static IQueryable<Guid> BlockedPartners(this B2BNetworkingDbContext db, Guid company) =>
        db.Connections.Where(c => c.Status == ConnectionStatus.BLOCKED &&
                (c.CompanyAId == company || c.CompanyBId == company))
            .Select(c => c.CompanyAId == company ? c.CompanyBId : c.CompanyAId);

    internal static IQueryable<Guid> SharedTenants(this B2BNetworkingDbContext db, Guid company, Guid partner) =>
        db.Memberships.Where(m => m.CompanyId == company && m.Status == "ACTIVE" &&
            db.Memberships.Any(other => other.CompanyId == partner && other.TenantId == m.TenantId && other.Status == "ACTIVE"))
            .Select(m => m.TenantId).Distinct();

    internal static async Task<Dictionary<Guid, CompanyConnectionView>> ConnectionSummariesAsync(
        this B2BNetworkingDbContext db, Guid? viewer, Guid[] ids,
        int cooldownSeconds, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var connections = viewer is { } own
            ? await db.Connections.AsNoTracking().Where(c =>
                c.CompanyAId == own && ids.Contains(c.CompanyBId) || c.CompanyBId == own && ids.Contains(c.CompanyAId)).ToListAsync(cancellationToken)
            : [];
        DateTimeOffset? RetryAt(Connection c)
        {
            var next = c.RetryAt(viewer!.Value, TimeSpan.FromSeconds(cooldownSeconds));
            return next > now ? next : null;
        }
        return connections.ToDictionary(c => c.CompanyAId == viewer ? c.CompanyBId : c.CompanyAId,
            c => new CompanyConnectionView(c.ConnectionId,
                ConnectionPrivacy.Status(c.Status.ToString(), c.BlockedByCompanyId, viewer!.Value),
                c.RequestedByCompanyId != viewer, RetryAt(c), c.Version));
    }
}
