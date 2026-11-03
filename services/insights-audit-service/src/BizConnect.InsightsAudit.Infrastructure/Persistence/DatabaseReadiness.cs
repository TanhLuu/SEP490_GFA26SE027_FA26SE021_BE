using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
namespace BizConnect.InsightsAudit.Infrastructure.Persistence;
public sealed class DatabaseReadiness(IServiceScopeFactory scopes):IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context,CancellationToken ct=default)
    {
        try {using var scope=scopes.CreateScope();var db=scope.ServiceProvider.GetRequiredService<InsightsAuditDbContext>();
            if(!await db.Database.CanConnectAsync(ct))return HealthCheckResult.Unhealthy("Owned database unavailable.");
            var tables=await db.Database.SqlQueryRaw<int>("SELECT COUNT(*)::int AS \"Value\" FROM information_schema.tables WHERE table_schema='public' AND table_name IN ('AuditEvent','MetricDefinition','MetricSnapshot','EngagementRiskProjection','ReportExportJob','AuditExportJob','InboxMessage','EngagementNarrativeJob')").SingleAsync(ct);
            return tables==8?HealthCheckResult.Healthy():HealthCheckResult.Unhealthy("Owned schema not initialized.");
        }catch{ return HealthCheckResult.Unhealthy("Owned database unavailable.");}
    }
}
