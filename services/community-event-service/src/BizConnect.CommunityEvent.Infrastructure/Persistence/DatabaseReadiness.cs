using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace BizConnect.CommunityEvent.Infrastructure.Persistence;
public sealed class DatabaseReadiness(CommunityEventDbContext db, BizConnect.Tenancy.TenantSchemaSettings storage, BizConnect.Tenancy.TenantSchemaRegistry registry, BizConnect.Tenancy.TenantSchemaProvisioner provisioner) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        try
        {
            // Verify the Phase 1 schema is accessible, not merely an open TCP connection.
            await db.InboxMessages.AsNoTracking().Select(x => x.EventId).Take(1).ToListAsync(cancellationToken);
            await db.OutboxMessages.AsNoTracking().Select(x => x.EventId).Take(1).ToListAsync(cancellationToken);
            // A READY association schema missing a migration of this build would fail its requests: report it.
            if (await BizConnect.Tenancy.TenantSchemaHealth.BehindAsync(storage, registry, provisioner, cancellationToken)is { } behind)
                return HealthCheckResult.Unhealthy(behind);
            return HealthCheckResult.Healthy();
        }
        catch (Exception)when (!cancellationToken.IsCancellationRequested)
        {
            return HealthCheckResult.Unhealthy("CommunityEvent persistence is unavailable.");
        }
    }
}
