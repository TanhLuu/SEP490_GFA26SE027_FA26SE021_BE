using BizConnect.BillingPayment.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BizConnect.BillingPayment.Infrastructure.Persistence.Configurations;

public sealed class ReconciliationBatchConfiguration : IEntityTypeConfiguration<ReconciliationBatch>
{
    public void Configure(EntityTypeBuilder<ReconciliationBatch> builder)
    {
        builder.ToTable("ReconciliationBatch", table =>
        {
            table.HasCheckConstraint("CK_ReconciliationBatch_provider_code", "\"provider_code\" IN ('MOMO')");
            table.HasCheckConstraint("CK_ReconciliationBatch_status", "\"status\" IN ('OPEN', 'MATCHED', 'NEED_REVIEW', 'CLOSED')");
            table.HasCheckConstraint("CK_ReconciliationBatch_period", "\"period_end\" > \"period_start\"");
        });
        builder.HasKey(entity => entity.ReconciliationBatchId);
        builder.Property(entity => entity.ReconciliationBatchId).HasColumnName("reconciliation_batch_id").HasColumnType("uuid").IsRequired().ValueGeneratedNever();
        builder.Property(entity => entity.ProviderCode).HasColumnName("provider_code").HasColumnType("character varying(50)").HasConversion<string>().HasMaxLength(50).IsRequired();
        builder.Property(entity => entity.PeriodStart).HasColumnName("period_start").HasColumnType("timestamp with time zone").IsRequired();
        builder.Property(entity => entity.PeriodEnd).HasColumnName("period_end").HasColumnType("timestamp with time zone").IsRequired();
        builder.Property(entity => entity.Status).HasColumnName("status").HasColumnType("character varying(20)").HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(entity => entity.CreatedAt).HasColumnName("created_at").HasColumnType("timestamp with time zone").IsRequired();
        builder.Property(entity => entity.ClosedAt).HasColumnName("closed_at").HasColumnType("timestamp with time zone");
    }
}