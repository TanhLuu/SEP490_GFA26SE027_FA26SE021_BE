using BizConnect.BillingPayment.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BizConnect.BillingPayment.Infrastructure.Persistence.Configurations;

public sealed class ReconciliationItemConfiguration : IEntityTypeConfiguration<ReconciliationItem>
{
    public void Configure(EntityTypeBuilder<ReconciliationItem> builder)
    {
        builder.ToTable("ReconciliationItem", table =>
        {
            table.HasCheckConstraint("CK_ReconciliationItem_match_status", "\"match_status\" IN ('MATCHED', 'MISSING_SYSTEM', 'MISSING_PROVIDER', 'AMOUNT_MISMATCH')");
            table.HasCheckConstraint("CK_ReconciliationItem_amounts", "\"provider_amount\" >= 0 AND (\"system_amount\" IS NULL OR \"system_amount\" >= 0)");
        });
        builder.HasKey(entity => entity.ReconciliationItemId);
        builder.Property(entity => entity.ReconciliationItemId).HasColumnName("reconciliation_item_id").HasColumnType("uuid").IsRequired().ValueGeneratedNever();
        builder.Property(entity => entity.ReconciliationBatchId).HasColumnName("reconciliation_batch_id").HasColumnType("uuid").IsRequired();
        builder.Property(entity => entity.PaymentTransactionId).HasColumnName("payment_transaction_id").HasColumnType("uuid");
        builder.Property(entity => entity.ProviderTransactionId).HasColumnName("provider_transaction_id").HasColumnType("character varying(180)").HasMaxLength(180).IsRequired();
        builder.Property(entity => entity.ProviderAmount).HasColumnName("provider_amount").HasColumnType("numeric(18,2)").IsRequired();
        builder.Property(entity => entity.SystemAmount).HasColumnName("system_amount").HasColumnType("numeric(18,2)");
        builder.Property(entity => entity.MatchStatus).HasColumnName("match_status").HasColumnType("character varying(30)").HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(entity => entity.Note).HasColumnName("note").HasColumnType("text");
        builder.HasOne<ReconciliationBatch>().WithMany().HasForeignKey(entity => entity.ReconciliationBatchId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<PaymentTransaction>().WithMany().HasForeignKey(entity => entity.PaymentTransactionId).OnDelete(DeleteBehavior.Restrict);
    }
}