using BizConnect.InsightsAudit.Application.Features.Reports;
using BizConnect.InsightsAudit.Infrastructure.External;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace BizConnect.InsightsAudit.Infrastructure.Messaging;

/// <summary>Opt-in scheduled reconciliation using the same authenticated adapters as the CLI.</summary>
public sealed class OwnerSyncWorker(IServiceScopeFactory scopes, IConfiguration config,
    TimeProvider clock, ILogger<OwnerSyncWorker> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        if (!config.GetValue<bool>("OwnerSync:Schedule:Enabled")) return;
        var seconds = config.GetValue("OwnerSync:Schedule:IntervalSeconds", 900);
        var days = config.GetValue("OwnerSync:Schedule:LookbackDays", 2);
        var pages = config.GetValue("OwnerSync:Schedule:MaxPages", 100);
        var rawTenants = config.GetSection("OwnerSync:Schedule:TenantIds").Get<string[]>() ?? [];
        if (seconds < 60 || days is < 1 or > 31 || pages is < 1 or > 10000 ||
            rawTenants.Any(x => !Guid.TryParse(x, out var id) || id == Guid.Empty))
            throw new InvalidOperationException("Invalid Insights synchronization schedule.");
        var tenants = rawTenants.Select(Guid.Parse).ToHashSet();
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(seconds));
        do
        {
            var today = BizConnect.Time.VietnamTime.DayStart(clock.GetUtcNow());
            // Platform's authenticated global lifecycle evidence includes newly provisioned tenants.
            // Replayed evidence must discover them too; schedule configuration may contain old seed IDs.
            try
            {
                using var scope = scopes.CreateScope();
                var sync = scope.ServiceProvider.GetRequiredService<OwnerProjectionSync>();
                var count = await sync.SyncEvidenceAsync("platform-tenant-service", null, pages, ct, id => tenants.Add(id));
                log.LogInformation("Insights platform audit sync: {Count} events, {Tenants} known tenants", count, tenants.Count);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { return; }
            catch { log.LogWarning("Insights tenant discovery failed; retained tenant scopes will be retried"); }
            // The Super Admin's catalogue and settings changes kept by other owners (IAM is read in the loop below).
            foreach (var producer in OwnerProjectionSync.PlatformChannels.Keys.Where(x => x is not ("platform-tenant-service" or "iam-service")))
            {
                try
                {
                    using var scope = scopes.CreateScope();
                    var sync = scope.ServiceProvider.GetRequiredService<OwnerProjectionSync>();
                    await sync.SyncEvidenceAsync(producer, null, pages, ct);
                }
                catch (OperationCanceledException) when (ct.IsCancellationRequested) { return; }
                catch { log.LogWarning("Insights platform evidence sync failed for {Producer}; retry on next cycle", producer); }
            }
            foreach (var producer in OwnerProjectionSync.Channels.Keys)
            {
                // Platform evidence was synchronized by tenant discovery above; Platform publishes no snapshots.
                if (producer == "platform-tenant-service") continue;
                Guid?[] targets = producer == "iam-service"
                    ? [null, .. tenants.Select(x => (Guid?)x)]
                    : tenants.Select(x => (Guid?)x).ToArray();
                foreach (var tenant in targets)
                {
                    // Reconcile the two projections independently: an unavailable snapshot endpoint
                    // cannot prevent audit ingestion, and an audit rejection cannot suppress metrics.
                    foreach (var projection in new[] { "evidence", "snapshots" })
                    {
                        if (projection == "snapshots" && (tenant is null || !ReportingCatalog.SnapshotProducers.Contains(producer))) continue;
                        try
                        {
                            using var scope = scopes.CreateScope();
                            var sync = scope.ServiceProvider.GetRequiredService<OwnerProjectionSync>();
                            var count = projection == "evidence"
                                ? await sync.SyncEvidenceAsync(producer, tenant, pages, ct)
                                : await sync.SyncSnapshotsAsync(producer, tenant!.Value, today.AddDays(1 - days), today.AddDays(1), ct);
                            log.LogInformation("Insights sync {Producer} {Tenant}: {Count} {Projection}", producer, tenant, count, projection);
                        }
                        catch (OperationCanceledException) when (ct.IsCancellationRequested) { return; }
                        catch
                        {
                            // Never log request payloads, JWTs, credentials or dependency exception bodies.
                            log.LogWarning("Insights {Projection} sync failed for {Producer} {Tenant}; retry on next cycle",
                                projection, producer, tenant);
                        }
                    }
                }
            }
        } while (await timer.WaitForNextTickAsync(ct));
    }
}
