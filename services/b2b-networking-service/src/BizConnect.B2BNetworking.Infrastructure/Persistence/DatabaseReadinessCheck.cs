using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace BizConnect.B2BNetworking.Infrastructure.Persistence;

public sealed class DatabaseReadinessCheck(B2BNetworkingDbContext db) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        try
        {
            return await db.Database.CanConnectAsync(cancellationToken)
                ? HealthCheckResult.Healthy() : HealthCheckResult.Unhealthy("B2B database unavailable");
        }
        catch { return HealthCheckResult.Unhealthy("B2B database unavailable"); }
    }
}
