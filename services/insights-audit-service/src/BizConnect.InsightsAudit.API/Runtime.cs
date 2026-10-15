using BizConnect.InsightsAudit.Application;
using BizConnect.InsightsAudit.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;
namespace BizConnect.InsightsAudit.API;
public sealed class DatabaseReadiness(IServiceScopeFactory scopes):IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context,CancellationToken ct=default)
    {
        try {using var scope=scopes.CreateScope();var db=scope.ServiceProvider.GetRequiredService<InsightsAuditDbContext>();
            if(!await db.Database.CanConnectAsync(ct))return HealthCheckResult.Unhealthy("Owned database unavailable.");
            var tables=await db.Database.SqlQueryRaw<int>("SELECT COUNT(*)::int AS \"Value\" FROM information_schema.tables WHERE table_schema='public' AND table_name IN ('AuditEvent','MetricDefinition','MetricSnapshot','EngagementRiskProjection','ReportExportJob','AuditExportJob','InboxMessage','OutboxMessage','EngagementNarrativeJob')").SingleAsync(ct);
            return tables==9?HealthCheckResult.Healthy():HealthCheckResult.Unhealthy("Owned schema not initialized.");
        }catch{ return HealthCheckResult.Unhealthy("Owned database unavailable.");}
    }
}
public sealed class ExportWorker(IServiceScopeFactory scopes,IConfiguration config,ILogger<ExportWorker> log):BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        if(!config.GetValue("Exports:WorkerEnabled",true))return;
        using var timer=new PeriodicTimer(TimeSpan.FromSeconds(5));
        while(await timer.WaitForNextTickAsync(ct)) {
            try {using var scope=scopes.CreateScope();await scope.ServiceProvider.GetRequiredService<IReportingStore>().ProcessExportsAsync(ct);}
            catch(OperationCanceledException)when(ct.IsCancellationRequested){return;}
            catch{log.LogWarning("Insights export worker could not complete its cycle.");}
        }
    }
}
