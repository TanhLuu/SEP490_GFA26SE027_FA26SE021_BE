using BizConnect.PlatformTenant.Infrastructure.Persistence;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace BizConnect.PlatformTenant.API.Health;

public sealed class PlatformTenantDatabaseHealthCheck(IServiceScopeFactory scopeFactory) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<PlatformTenantDbContext>();
            var canConnect = await dbContext.Database.CanConnectAsync(cancellationToken);
            if (canConnect && (await Microsoft.EntityFrameworkCore.RelationalDatabaseFacadeExtensions.GetPendingMigrationsAsync(dbContext.Database, cancellationToken)).Any())
                return HealthCheckResult.Unhealthy("platform_tenant_db has unapplied migrations.");

            return canConnect
                ? HealthCheckResult.Healthy("platform_tenant_db is reachable.")
                : HealthCheckResult.Unhealthy("platform_tenant_db is not reachable.");
        }
        catch (Exception exception)
        {
            return HealthCheckResult.Unhealthy(
                "platform_tenant_db health check failed.",
                exception);
        }
    }
}
