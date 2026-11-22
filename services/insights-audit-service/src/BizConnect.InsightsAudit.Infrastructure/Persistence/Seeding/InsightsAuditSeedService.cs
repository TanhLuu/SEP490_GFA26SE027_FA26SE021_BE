using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using BizConnect.Persistence;
using BizConnect.InsightsAudit.Application.Features.Reports;
using BizConnect.InsightsAudit.Domain.Entities;
using BizConnect.InsightsAudit.Domain.Rules;
using Microsoft.EntityFrameworkCore;
using static BizConnect.InsightsAudit.Infrastructure.Persistence.Stores.StoreSupport;

namespace BizConnect.InsightsAudit.Infrastructure.Persistence.Seeding;

/// <summary>Creates missing reference data after migrations; replay preserves existing definitions and SA's schedule.</summary>
public sealed class InsightsAuditSeedService(InsightsAuditDbContext db, TimeProvider clock)
{
    public async Task SeedAsync(CancellationToken ct = default)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        // Keep the catalog's existing lock so concurrent initializers use the same transaction boundary.
        await LockAsync(db, "fixed-metric-catalog", ct);
        var initialized = await SystemSeedState.IsCompleteAsync(db, ct);
        if (initialized) return;
        foreach (var definition in ReportingCatalog.Definitions)
        {
            var id = ReportingRules.StableId("metric:" + definition.Code);
            if (!await db.MetricDefinitions.AnyAsync(x => x.MetricDefinitionId == id, ct))
                db.MetricDefinitions.Add(new()
                {
                    MetricDefinitionId = id,
                    Code = definition.Code,
                    Unit = definition.Unit,
                    Description = definition.Semantics
                });
        }
        if (!await db.EngagementSchedules.AnyAsync(x => x.SettingsId == EngagementScheduleSettings.SingletonId, ct))
            db.EngagementSchedules.Add(new()
            {
                Enabled = true,
                IntervalHours = 24,
                RunAtHour = 2,
                UpdatedAt = Micro(clock.GetUtcNow()),
                Version = 1
            });
        await db.SaveChangesAsync(ct);
        await SystemSeedState.CompleteAsync(db, ct);
        await tx.CommitAsync(ct);
    }
}

public sealed class InsightsAuditSeedServiceStartup(IServiceScopeFactory scopes) : IHostedService
{
    public async Task StartAsync(CancellationToken ct)
    {
        using var scope = scopes.CreateScope();
        await scope.ServiceProvider.GetRequiredService<InsightsAuditSeedService>().SeedAsync(ct);
    }
    public Task StopAsync(CancellationToken ct) => Task.CompletedTask;
}
