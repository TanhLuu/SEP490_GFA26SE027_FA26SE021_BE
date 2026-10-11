using BizConnect.InsightsAudit.Infrastructure.Integration;

namespace BizConnect.InsightsAudit.API;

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
        var tenants = rawTenants.Select(Guid.Parse).Distinct().ToArray();
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(seconds));
        do
        {
            var today = new DateTimeOffset(clock.GetUtcNow().UtcDateTime.Date, TimeSpan.Zero);
            foreach (var producer in OwnerProjectionSync.Channels.Keys)
            {
                Guid?[] targets = producer is "platform-tenant-service" or "iam-service"
                    ? [null, .. tenants.Select(x => (Guid?)x)]
                    : tenants.Select(x => (Guid?)x).ToArray();
                foreach (var tenant in targets)
                {
                    try
                    {
                        using var scope = scopes.CreateScope();
                        var sync = scope.ServiceProvider.GetRequiredService<OwnerProjectionSync>();
                        var result = await sync.RunAsync(producer, tenant, today.AddDays(1 - days),
                            today.AddDays(1), pages, ct);
                        log.LogInformation("Insights sync {Producer} {Tenant}: {Snapshots} snapshots, {Evidence} events",
                            producer, tenant, result.Snapshots, result.Evidence);
                    }
                    catch (OperationCanceledException) when (ct.IsCancellationRequested) { return; }
                    catch
                    {
                        // Never log request payloads, JWTs, credentials or dependency exception bodies.
                        log.LogWarning("Insights sync failed for {Producer} {Tenant}; retry on next cycle",
                            producer, tenant);
                    }
                }
            }
        } while (await timer.WaitForNextTickAsync(ct));
    }
}
