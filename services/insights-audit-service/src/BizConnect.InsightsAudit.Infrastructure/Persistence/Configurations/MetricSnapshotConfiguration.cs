using Microsoft.EntityFrameworkCore.Metadata.Builders;
using BizConnect.InsightsAudit.Domain.Entities;
using Microsoft.EntityFrameworkCore;
namespace BizConnect.InsightsAudit.Infrastructure.Persistence.Configurations;

public sealed class MetricSnapshotConfiguration : IEntityTypeConfiguration<MetricSnapshot>
{
    public void Configure(EntityTypeBuilder<MetricSnapshot> builder)
    {
        builder.ToTable("MetricSnapshot");
        builder.HasKey(x => x.MetricSnapshotId);
        builder.Property(x => x.MetricSnapshotId).HasColumnName("metric_snapshot_id");
        builder.Property(x => x.MetricDefinitionId).HasColumnName("metric_definition_id");
        builder.Property(x => x.TenantId).HasColumnName("tenant_id");
        builder.Property(x => x.DimensionType).HasConversion<string>().HasColumnName("dimension_type").HasMaxLength(200).IsRequired();
        builder.Property(x => x.DimensionId).HasColumnName("dimension_id");
        builder.Property(x => x.DimensionLabel).HasColumnName("dimension_label").HasMaxLength(200);
        builder.Property(x => x.PeriodStart).HasColumnName("period_start");
        builder.Property(x => x.PeriodEnd).HasColumnName("period_end");
        builder.Property(x => x.NumericValue).HasColumnName("numeric_value").HasPrecision(24, 6);
        builder.Property(x => x.CapturedAt).HasColumnName("captured_at");
        builder.HasOne<MetricDefinition>().WithMany().HasForeignKey(x => x.MetricDefinitionId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => new { x.MetricDefinitionId, x.TenantId, x.DimensionType, x.DimensionId, x.PeriodStart, x.PeriodEnd }).IsUnique().AreNullsDistinct(false);
        builder.HasIndex(x => new { x.TenantId, x.PeriodStart, x.PeriodEnd });
        builder.ToTable("MetricSnapshot", t => {
            t.HasCheckConstraint("ck_snapshot_period", "period_start < period_end");
            t.HasCheckConstraint("ck_snapshot_dimension", "dimension_type IN ('NONE','PACKAGE','INDUSTRY') AND ((dimension_type = 'NONE' AND dimension_id IS NULL) OR (dimension_type <> 'NONE' AND dimension_id IS NOT NULL))");
        });
    }
}
