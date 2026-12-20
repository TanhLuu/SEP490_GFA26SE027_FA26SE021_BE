using BizConnect.InsightsAudit.Application.Features.Audit;
using BizConnect.InsightsAudit.Domain.Rules;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace BizConnect.InsightsAudit.Infrastructure.External;

/// <summary>Refreshes existing owner evidence after authorization, in exactly the requested scope.</summary>
/// <remarks>Each scope (one association, or the platform) refreshes at most once a minute. A fresh result is returned
/// without waiting on anyone; concurrent searches of the same scope share one refresh; scopes never wait for each other.</remarks>
public sealed class AuditRefresh : IAuditRefresh
{
    public static readonly TimeSpan Freshness = TimeSpan.FromSeconds(60);
    private const int MaximumCachedScopes = 128;
    private sealed record Cached(DateTimeOffset AttemptedAt, AuditSynchronization Result);

    private readonly TimeProvider clock;
    private readonly Func<string, Guid?, Task<string>> refreshOwner;
    private readonly object sync = new();
    private readonly Dictionary<Guid, Cached> cache = [];
    private readonly Dictionary<Guid, Task<AuditSynchronization>> running = [];

    public AuditRefresh(IServiceScopeFactory scopes, IConfiguration config, TimeProvider clock, ILogger<AuditRefresh> log)
        : this(clock, (producer, tenant) => RefreshOwnerAsync(scopes, config, log, producer, tenant)) { }

    internal AuditRefresh(TimeProvider clock, Func<string, Guid?, Task<string>> refreshOwner)
    {
        this.clock = clock;
        this.refreshOwner = refreshOwner;
    }

    public Task<AuditSynchronization> RefreshAsync(Guid? tenant, CancellationToken ct)
    {
        ReportingRules.Require(tenant != Guid.Empty, "INVALID_TENANT_SCOPE");
        var key = tenant ?? Guid.Empty;
        Task<AuditSynchronization> refresh;
        lock (sync)
        {
            if (cache.TryGetValue(key, out var cached) && clock.GetUtcNow() - cached.AttemptedAt < Freshness)
                return Task.FromResult(cached.Result);
            if (!running.TryGetValue(key, out refresh!))
            {
                refresh = RunAsync(tenant, key);
                running[key] = refresh;
            }
        }
        // The shared refresh is bounded by per-owner timeouts; one caller leaving does not cancel it for the others.
        return refresh.WaitAsync(ct);
    }

    private async Task<AuditSynchronization> RunAsync(Guid? tenant, Guid key)
    {
        // Return to the caller before any work, so the refresh is registered as running before it can finish.
        await Task.Yield();
        try
        {
            // Other owners require a tenant-bound service token. Never request global evidence from them.
            var producers = tenant is null
                ? OwnerProjectionSync.PlatformChannels.Keys.ToArray()
                : OwnerProjectionSync.Channels.Keys.ToArray();
            // Each source has its own DI scope/DbContext and timeout. One outage cannot suppress another source.
            var results = await Task.WhenAll(producers.Select(producer => refreshOwner(producer, tenant)));
            var status = results.All(x => x == "UPDATED") ? "UPDATED"
                : results.Contains("UNAVAILABLE") ? "UNAVAILABLE" : "NOT_CONFIGURED";
            lock (sync)
            {
                cache.TryGetValue(key, out var previous);
                var state = new AuditSynchronization(status,
                    status == "UPDATED" ? clock.GetUtcNow() : previous?.Result.LastSynchronizedAt);
                if (previous is null && cache.Count >= MaximumCachedScopes)
                    cache.Remove(cache.MinBy(x => x.Value.AttemptedAt).Key);
                // Coalesce successful and failed reads from completion; keep tenants' freshness independent.
                cache[key] = new(clock.GetUtcNow(), state);
                return state;
            }
        }
        finally
        {
            lock (sync) running.Remove(key);
        }
    }

    private static async Task<string> RefreshOwnerAsync(IServiceScopeFactory scopes, IConfiguration config, ILogger log,
        string producer, Guid? tenant)
    {
        if (string.IsNullOrWhiteSpace(config[$"OwnerSync:{producer}:BaseUrl"]) ||
            string.IsNullOrWhiteSpace(config["OwnerSync:PrivateKeyPath"]))
            return "NOT_CONFIGURED";
        try
        {
            using var scope = scopes.CreateScope();
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(8));
            var sync = scope.ServiceProvider.GetRequiredService<OwnerProjectionSync>();
            await sync.SyncEvidenceAsync(producer, tenant, config.GetValue("OwnerSync:Schedule:MaxPages", 100), timeout.Token);
            return "UPDATED";
        }
        catch
        {
            // Retain immutable evidence. Dependency exception bodies, tokens and payloads are not logged.
            log.LogWarning("Audit refresh failed for {Producer} {Tenant}; retained evidence remains available", producer, tenant);
            return "UNAVAILABLE";
        }
    }
}
