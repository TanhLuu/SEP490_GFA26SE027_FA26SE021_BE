using System.Text.Json;
using BizConnect.InsightsAudit.Application.Features.Reports;
using BizConnect.InsightsAudit.Domain.Enums;
using BizConnect.InsightsAudit.Domain.Rules;
using Microsoft.EntityFrameworkCore;
using static BizConnect.InsightsAudit.Infrastructure.Persistence.Stores.StoreSupport;

namespace BizConnect.InsightsAudit.Infrastructure.Persistence.Stores;

public sealed class ReportStore(InsightsAuditDbContext db, TimeProvider clock) : IReportStore
{
    private DateTimeOffset Now => Micro(clock.GetUtcNow());
    public async Task SeedCatalogAsync(CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await LockAsync(db, "fixed-metric-catalog", ct);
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
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }
    public async Task CaptureAsync(OwnerMetric value, CancellationToken ct)
    {
        var definition = ReportingCatalog.DefinitionFor(value.Code);
        ReportingRules.Require(value.Producer == definition.Producer, "METRIC_OWNER_MISMATCH", 403);
        ReportingRules.Period(value.PeriodStart, value.PeriodEnd);
        ReportingRules.Require(value.CapturedAt.Offset == TimeSpan.Zero && value.CapturedAt <= Now.AddSeconds(30) && value.Value >= 0);
        ReportingRules.Require(value.TenantId != Guid.Empty && value.DimensionId != Guid.Empty);
        ReportingRules.Require(Enum.TryParse<MetricDimensionType>(value.DimensionType,
            out var dimensionType) && Enum.IsDefined(dimensionType) && dimensionType.ToString() == value.DimensionType);
        ReportingRules.Require((dimensionType == MetricDimensionType.NONE) == (value.DimensionId is null));
        ReportingRules.Require(value.DimensionLabel is null || value.DimensionLabel.Length <= 200);
        value = value with
        {
            CapturedAt = Micro(value.CapturedAt)
        };
        var metricId = ReportingRules.StableId("metric:" + value.Code);
        var snapshotId = ReportingRules.StableId(JsonSerializer.Serialize(new
        {
            metricId,
            value.TenantId,
            value.DimensionType,
            value.DimensionId,
            value.PeriodStart,
            value.PeriodEnd
        }, Json));
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await LockAsync(db, "snapshot:" + snapshotId, ct);
        var row = await db.MetricSnapshots.SingleOrDefaultAsync(x => x.MetricDefinitionId == metricId
            && x.TenantId == value.TenantId
            && x.DimensionType == dimensionType
            && x.DimensionId == value.DimensionId
            && x.PeriodStart == value.PeriodStart
            && x.PeriodEnd == value.PeriodEnd,
            ct);
        if (row is not null && row.CapturedAt > value.CapturedAt)
        {
            await tx.CommitAsync(ct);
            return;
        }
        if (row is not null && row.CapturedAt == value.CapturedAt)
        {
            ReportingRules.Require(row.NumericValue == value.Value && row.DimensionLabel == value.DimensionLabel, "SNAPSHOT_REPLAY_CONFLICT", 409);
            await tx.CommitAsync(ct);
            return;
        }
        if (!await db.MetricDefinitions.AnyAsync(x => x.MetricDefinitionId == metricId, ct))
        {
            // Different dimensions can race while registering the shared definition.
            await LockAsync(db, "definition:" + metricId, ct);
            if (!await db.MetricDefinitions.AnyAsync(x => x.MetricDefinitionId == metricId, ct))
                db.MetricDefinitions.Add(new()
                {
                    MetricDefinitionId = metricId,
                    Code = value.Code,
                    Unit = definition.Unit,
                    Description = definition.Semantics
                });
        }
        if (row is null)
        {
            row = new()
            {
                MetricSnapshotId = snapshotId,
                MetricDefinitionId = metricId,
                TenantId = value.TenantId,
                DimensionType = dimensionType,
                DimensionId = value.DimensionId,
                PeriodStart = value.PeriodStart,
                PeriodEnd = value.PeriodEnd
            };
            db.MetricSnapshots.Add(row);
        }
        row.NumericValue = value.Value;
        row.DimensionLabel = value.DimensionLabel;
        row.CapturedAt = value.CapturedAt;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }
    public async Task<ReportResult> ReportAsync(Guid tenant, string code, PeriodFilter period, CancellationToken ct)
    {
        ReportingCatalog.Validate(code, period);
        var codes = ReportingCatalog.Definitions.Where(x => x.Family == code).Select(x => x.Code).ToArray();
        async Task<IReadOnlyList<MetricRow>> Read(PeriodFilter p)
        {
            var rows = await (from s in db.MetricSnapshots.AsNoTracking()
                              join d in db.MetricDefinitions.AsNoTracking() on s.MetricDefinitionId equals d.MetricDefinitionId
                              where s.TenantId == tenant
                                  && codes.Contains(d.Code)
                                  && s.PeriodStart >= p.Start
                                  && s.PeriodEnd <= p.End
                                  && s.PeriodStart.TimeOfDay == p.Start.TimeOfDay
                                  && (d.Description != "CURRENT_STATE_AT_CAPTURE" || s.CapturedAt < p.End)
                              orderby d.Code, s.PeriodStart, s.DimensionId
                              select new MetricRow(d.Code,
                                  d.Unit,
                                  d.Description!,
                                  s.DimensionType,
                                  s.DimensionId,
                                  s.DimensionLabel,
                                  s.NumericValue,
                                  s.PeriodStart,
                                  s.PeriodEnd,
                                  s.CapturedAt)).Take(5001).ToArrayAsync(ct);
            ReportingRules.Require(rows.Length <= 5000, "REPORT_LIMIT_EXCEEDED", 413);
            return rows.GroupBy(x => new { x.Code, x.DimensionType, x.DimensionId }).Select(g =>
            {
                var latest = g.OrderByDescending(x => x.CapturedAt).First();
                return latest.Semantics == "CURRENT_STATE_AT_CAPTURE" ? latest : latest with
                {
                    Value = g.Sum(x => x.Value),
                    Start = p.Start,
                    End = p.End
                };
            }).OrderBy(x => x.Code).ThenBy(x => x.DimensionId).ToArray();
        }
        var current = await Read(period);
        var previous = await Read(new(period.Start - (period.End - period.Start), period.Start));
        return new(code, tenant, period, current, previous, current.Count == 0 ? "NOT_AVAILABLE" : "OBSERVED_DATA");
    }
}
