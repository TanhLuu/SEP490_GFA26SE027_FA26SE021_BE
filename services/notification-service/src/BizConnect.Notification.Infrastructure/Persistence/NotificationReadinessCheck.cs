using BizConnect.Tenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace BizConnect.Notification.Infrastructure.Persistence;

public sealed class NotificationReadinessCheck(NotificationDbContext db, TenantSchemaSettings storage, TenantSchemaRegistry registry,
    TenantSchemaProvisioner provisioner) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken ct = default)
    {
        try
        {
            if (!await db.Database.CanConnectAsync(ct) || (await db.Database.GetPendingMigrationsAsync(ct)).Any())
                return HealthCheckResult.Unhealthy("Notification database or baseline migration unavailable.");
            await db.NotificationTemplates.CountAsync(ct);
            await db.EmailConfigurations.CountAsync(ct);
            if (await TenantSchemaHealth.BehindAsync(storage, registry, provisioner, ct) is { } behind)
                return HealthCheckResult.Unhealthy(behind);
            return HealthCheckResult.Healthy("Persistence ready; external SMTP verification is independent of readiness.");
        }
        catch (Exception error) when (error is not OperationCanceledException)
        {
            // Connection/provider errors can expose secrets; do not attach their raw exception to the health response.
            return HealthCheckResult.Unhealthy("Notification persistence unavailable.");
        }
    }
}
