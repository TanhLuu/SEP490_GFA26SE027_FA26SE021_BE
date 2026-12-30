using BizConnect.Tenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace BizConnect.Persistence;

public sealed record IntegrationRetentionOptions(bool Enabled, int OutboxDays = 7, int InboxDays = 30,
    int BatchSize = 500, int MaxBatchesPerRun = 10, int IntervalMinutes = 60)
{
    public void Validate()
    {
        if (OutboxDays is < 1 or > 3650 || InboxDays < 30 || InboxDays < OutboxDays || InboxDays > 3650 ||
            BatchSize is < 1 or > 5000 || MaxBatchesPerRun is < 1 or > 100 || IntervalMinutes is < 1 or > 1440)
            throw new InvalidOperationException("Invalid IntegrationRetention settings; keep inbox deduplication for at least 30 days and longer than outbox.");
    }
}

// Some completed inbox rows remain permanent business evidence (e.g. Insights audit provenance).
// SystemTables: the service keeps integration messages in public too; false when they live only in association schemas.
// KeepTypes: event types whose completed rows are still read as evidence later (e.g. a prepared administrator), however old.
public sealed record IntegrationRetentionPolicy(bool KeepInbox = false, bool SystemTables = true, params string[] KeepTypes);
public sealed record IntegrationRetentionResult(int Outbox, int Inbox);

/// <summary>Only terminal, timestamped integration messages expire. Pending/failed messages and the kept types never do.</summary>
public sealed class IntegrationRetentionService<TDb>(TDb db, IntegrationRetentionOptions options,
    IntegrationRetentionPolicy policy, TimeProvider clock) where TDb : DbContext
{
    public async Task<IntegrationRetentionResult> PurgeAsync(CancellationToken ct)
    {
        options.Validate();
        if (!db.Database.IsNpgsql()) return new(0, 0);
        var outbox = 0; var inbox = 0; var now = clock.GetUtcNow();
        foreach (var entity in db.Model.GetEntityTypes().Where(e => e.ClrType.Name is "OutboxMessage" or "InboxMessage"))
        {
            var isInbox = entity.ClrType.Name == "InboxMessage";
            if (isInbox && policy.KeepInbox) continue;
            var timestamp = entity.FindProperty(isInbox ? "ProcessedAt" : "PublishedAt");
            var status = entity.FindProperty("Status");
            var type = entity.FindProperty("EventType");
            if (timestamp is null || status is null || type is null || entity.GetTableName() is not { } table) continue;
            var store = StoreObjectIdentifier.Table(table, entity.GetSchema());
            using var quotes = new NpgsqlCommandBuilder();
            string Quote(string name) => quotes.QuoteIdentifier(name);
            var target = entity.GetSchema() is { } schema ? Quote(schema) + "." + Quote(table) : Quote(table);
            var stateColumn = Quote(status.GetColumnName(store)!); var timeColumn = Quote(timestamp.GetColumnName(store)!);
            var typeColumn = Quote(type.GetColumnName(store)!);
            var terminal = isInbox ? "PROCESSED" : "PUBLISHED";
            var cutoff = now.AddDays(-(isInbox ? options.InboxDays : options.OutboxDays));
            // Identifiers come only from the EF model. Values are bound, never interpolated into SQL.
            // SKIP LOCKED avoids active deliveries; the predicate is repeated on DELETE as a final fence.
            var sql = $$"""
                WITH expired AS (
                  SELECT ctid FROM {{target}} WHERE {{stateColumn}} = {0} AND {{timeColumn}} < {1} AND {{typeColumn}} <> ALL({3})
                  ORDER BY {{timeColumn}}, ctid LIMIT {2} FOR UPDATE SKIP LOCKED
                )
                DELETE FROM {{target}} AS message USING expired
                WHERE message.ctid = expired.ctid AND message.{{stateColumn}} = {0} AND message.{{timeColumn}} < {1}
                """;
            for (var batch = 0; batch < options.MaxBatchesPerRun; batch++)
            {
                var removed = await db.Database.ExecuteSqlRawAsync(sql, new object[] { terminal, cutoff, options.BatchSize, policy.KeepTypes }, ct);
                if (isInbox) inbox += removed; else outbox += removed;
                if (removed < options.BatchSize) break;
            }
        }
        return new(outbox, inbox);
    }
}

public sealed class IntegrationRetentionWorker<TDb>(IServiceScopeFactory scopes, IntegrationRetentionOptions options,
    IntegrationRetentionPolicy policy, ILogger<IntegrationRetentionWorker<TDb>> logger) : BackgroundService where TDb : DbContext
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Enabled) return;
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var system = TenantData.ForSystem();
                if (policy.SystemTables) await PurgeScopeAsync(stoppingToken);
                await using var registryScope = scopes.CreateAsyncScope();
                if (registryScope.ServiceProvider.GetService<ITenantSchemaLookup>() is { } registry)
                    foreach (var tenant in await registry.ReadyTenantsAsync(stoppingToken))
                    {
                        try { using var tenantScope = TenantData.ForTenant(tenant); await PurgeScopeAsync(stoppingToken); }
                        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { throw; }
                        catch (Exception) { logger.LogWarning("Integration retention failed for one association; continuing."); }
                    }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception) { logger.LogWarning("Integration retention failed; retrying at the next interval."); }
            try { await Task.Delay(TimeSpan.FromMinutes(options.IntervalMinutes), stoppingToken); }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
        }
    }

    private async Task PurgeScopeAsync(CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        var result = await scope.ServiceProvider.GetRequiredService<IntegrationRetentionService<TDb>>().PurgeAsync(ct);
        if (result.Outbox + result.Inbox > 0)
            logger.LogInformation("Integration retention removed {Outbox} published and {Inbox} processed messages.", result.Outbox, result.Inbox);
    }
}

public static class IntegrationRetentionRegistration
{
    public static IServiceCollection AddIntegrationRetention<TDb>(this IServiceCollection services, IConfiguration configuration,
        bool keepInbox = false, bool systemTables = true, params string[] keepTypes) where TDb : DbContext
    {
        var section = configuration.GetSection("IntegrationRetention");
        var options = new IntegrationRetentionOptions(section.GetValue("Enabled", false), section.GetValue("OutboxDays", 7),
            section.GetValue("InboxDays", 30), section.GetValue("BatchSize", 500), section.GetValue("MaxBatchesPerRun", 10), section.GetValue("IntervalMinutes", 60));
        options.Validate();
        services.AddSingleton(options); services.AddSingleton(new IntegrationRetentionPolicy(keepInbox, systemTables, keepTypes));
        services.AddScoped(sp => new IntegrationRetentionService<TDb>(sp.GetRequiredService<TDb>(), options,
            sp.GetRequiredService<IntegrationRetentionPolicy>(), sp.GetService<TimeProvider>() ?? TimeProvider.System));
        services.AddHostedService<IntegrationRetentionWorker<TDb>>();
        return services;
    }
}
