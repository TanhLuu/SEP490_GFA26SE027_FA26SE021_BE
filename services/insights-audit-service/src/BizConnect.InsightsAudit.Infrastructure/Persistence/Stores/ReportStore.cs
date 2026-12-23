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
    public async Task CaptureAsync(OwnerMetric value, CancellationToken ct)
    {
        var definition = ReportingCatalog.DefinitionFor(value.Code);
        ReportingRules.Require(value.Producer == definition.Producer, "METRIC_OWNER_MISMATCH", InsightsFailureKind.Forbidden);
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
            ReportingRules.Require(row.NumericValue == value.Value && row.DimensionLabel == value.DimensionLabel, "SNAPSHOT_REPLAY_CONFLICT", InsightsFailureKind.Conflict);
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
}
