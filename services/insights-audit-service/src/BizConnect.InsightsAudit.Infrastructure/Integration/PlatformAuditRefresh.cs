using BizConnect.InsightsAudit.Application;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace BizConnect.InsightsAudit.Infrastructure.Integration;

/// <summary>Refreshes owner lifecycle evidence on authorized SA reads, without a new public ingest API.</summary>
public sealed class PlatformAuditRefresh(IServiceScopeFactory scopes, IConfiguration config,
    TimeProvider clock, ILogger<PlatformAuditRefresh> log) : IPlatformAuditRefresh, IDisposable
{
    private readonly SemaphoreSlim gate = new(1, 1);
    private DateTimeOffset? attemptedAt;
    private AuditSynchronization state = new("NOT_CONFIGURED", null);

    public async Task<AuditSynchronization> RefreshAsync(CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(config["OwnerSync:platform-tenant-service:BaseUrl"]) ||
            string.IsNullOrWhiteSpace(config["OwnerSync:PrivateKeyPath"]))
            return new("NOT_CONFIGURED", state.LastSynchronizedAt);
        await gate.WaitAsync(ct);
        try
        {
            // Coalesce page/search requests in the same short interval, including dependency failures.
            if (attemptedAt is { } last && clock.GetUtcNow() - last < TimeSpan.FromSeconds(5)) return state;
            attemptedAt = clock.GetUtcNow();
            try
            {
                using var scope = scopes.CreateScope();
                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
                timeout.CancelAfter(TimeSpan.FromSeconds(8));
                var sync = scope.ServiceProvider.GetRequiredService<OwnerProjectionSync>();
                await sync.SyncEvidenceAsync("platform-tenant-service", null, config.GetValue("OwnerSync:Schedule:MaxPages",100), timeout.Token);
                state = new("UPDATED", clock.GetUtcNow());
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { attemptedAt = null; throw; }
            catch
            {
                // Keep existing immutable evidence available; never expose dependency exceptions or secrets.
                state = new("UNAVAILABLE", state.LastSynchronizedAt);
                log.LogWarning("Platform audit refresh failed; retained evidence remains available");
            }
            // Coalescing starts at completion, so a slow outage cannot queue repeated full scans.
            attemptedAt = clock.GetUtcNow();
            return state;
        }
        finally { gate.Release(); }
    }

    public void Dispose() => gate.Dispose();
}
