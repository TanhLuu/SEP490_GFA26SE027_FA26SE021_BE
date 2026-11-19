using BizConnect.InsightsAudit.Application.Features.Audit;
using BizConnect.InsightsAudit.Domain.Rules;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace BizConnect.InsightsAudit.Infrastructure.External;

/// <summary>Refreshes existing owner evidence after authorization, in exactly the requested scope.</summary>
public sealed class AuditRefresh(IServiceScopeFactory scopes, IConfiguration config,
    TimeProvider clock, ILogger<AuditRefresh> log) : IAuditRefresh, IDisposable
{
    private sealed record Cached(DateTimeOffset AttemptedAt, AuditSynchronization Result);
    private readonly SemaphoreSlim gate = new(1, 1);
    private readonly Dictionary<Guid, Cached> cache = [];
    private const int MaximumCachedScopes = 128;

    public async Task<AuditSynchronization> RefreshAsync(Guid? tenant, CancellationToken ct)
    {
        ReportingRules.Require(tenant != Guid.Empty, "INVALID_TENANT_SCOPE");
        await gate.WaitAsync(ct);
        try
        {
            var key = tenant ?? Guid.Empty;
            cache.TryGetValue(key, out var previous);
            if (previous is not null && clock.GetUtcNow() - previous.AttemptedAt < TimeSpan.FromSeconds(60))
                return previous.Result;

            // Other owners require a tenant-bound service token. Never request global evidence from them.
            var producers = tenant is null
                ? OwnerProjectionSync.PlatformChannels.Keys.ToArray()
                : OwnerProjectionSync.Channels.Keys.ToArray();
            // Each source has its own DI scope/DbContext and timeout. One outage cannot suppress another source.
            var results = await Task.WhenAll(producers.Select(producer => RefreshOwnerAsync(producer, tenant, ct)));
            ct.ThrowIfCancellationRequested();
            var status = results.All(x => x == "UPDATED") ? "UPDATED"
                : results.Contains("UNAVAILABLE") ? "UNAVAILABLE" : "NOT_CONFIGURED";
            var state = new AuditSynchronization(status,
                status == "UPDATED" ? clock.GetUtcNow() : previous?.Result.LastSynchronizedAt);
            if (!cache.ContainsKey(key) && cache.Count >= MaximumCachedScopes)
                cache.Remove(cache.MinBy(x => x.Value.AttemptedAt).Key);
            // Coalesce successful and failed reads from completion; keep tenants' freshness independent.
            cache[key] = new(clock.GetUtcNow(), state);
            return state;
        }
        finally { gate.Release(); }
    }

    private async Task<string> RefreshOwnerAsync(string producer, Guid? tenant, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(config[$"OwnerSync:{producer}:BaseUrl"]) ||
            string.IsNullOrWhiteSpace(config["OwnerSync:PrivateKeyPath"]))
            return "NOT_CONFIGURED";
        try
        {
            using var scope = scopes.CreateScope();
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(TimeSpan.FromSeconds(8));
            var sync = scope.ServiceProvider.GetRequiredService<OwnerProjectionSync>();
            await sync.SyncEvidenceAsync(producer, tenant, config.GetValue("OwnerSync:Schedule:MaxPages", 100), timeout.Token);
            return "UPDATED";
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch
        {
            // Retain immutable evidence. Dependency exception bodies, tokens and payloads are not logged.
            log.LogWarning("Audit refresh failed for {Producer} {Tenant}; retained evidence remains available", producer, tenant);
            return "UNAVAILABLE";
        }
    }

    public void Dispose() => gate.Dispose();
}
