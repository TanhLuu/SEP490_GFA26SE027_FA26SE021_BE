using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace BizConnect.CommunityEvent.Infrastructure.Persistence;
public sealed class DatabaseReadiness(BizConnect.Tenancy.TenantSchemaRegistry registry, BizConnect.Tenancy.TenantSchemaProvisioner provisioner) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        try
        {
            // Reading the registry proves the public schema is migrated, not merely an open TCP connection; a READY
            // association schema missing a migration of this build would fail its requests: report it.
            if (await BizConnect.Tenancy.TenantSchemaHealth.BehindAsync(registry, provisioner, cancellationToken)is { } behind)
                return HealthCheckResult.Unhealthy(behind);
            return HealthCheckResult.Healthy();
        }
        catch (Exception)when (!cancellationToken.IsCancellationRequested)
        {
            return HealthCheckResult.Unhealthy("CommunityEvent persistence is unavailable.");
        }
    }
}
