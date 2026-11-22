using Microsoft.EntityFrameworkCore.Metadata.Builders;
using BizConnect.InsightsAudit.Domain.Entities;
using Microsoft.EntityFrameworkCore;
namespace BizConnect.InsightsAudit.Infrastructure.Persistence.Configurations;

public sealed class MetricDefinitionConfiguration : IEntityTypeConfiguration<MetricDefinition>
{
    public void Configure(EntityTypeBuilder<MetricDefinition> builder)
    {
        builder.ToTable("MetricDefinition");
        builder.HasKey(x => x.MetricDefinitionId);
        builder.Property(x => x.MetricDefinitionId).HasColumnName("metric_definition_id");
        builder.Property(x => x.Code).HasColumnName("code").HasMaxLength(200).IsRequired();
        builder.Property(x => x.Unit).HasColumnName("unit").HasMaxLength(200).IsRequired();
        builder.Property(x => x.Description).HasColumnName("description").HasMaxLength(3000);
        builder.HasIndex(x => x.Code).IsUnique();
        builder.ToTable("MetricDefinition", t => {
            t.HasCheckConstraint("ck_metric_unit", "unit IN ('COUNT','PERCENT','AMOUNT','SCORE')");
        });
    }
}
