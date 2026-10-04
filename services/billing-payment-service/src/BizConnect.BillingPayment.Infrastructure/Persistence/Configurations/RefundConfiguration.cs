using BizConnect.BillingPayment.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BizConnect.BillingPayment.Infrastructure.Persistence.Configurations;

public sealed class RefundConfiguration : IEntityTypeConfiguration<Refund>
{
    public void Configure(EntityTypeBuilder<Refund> builder)
    {
        builder.ToTable("Refund", table =>
        {
            table.HasCheckConstraint("CK_Refund_status", "\"status\" IN ('REQUESTED', 'APPROVED', 'PROCESSING', 'SUCCEEDED', 'FAILED', 'REJECTED')");
            table.HasCheckConstraint("CK_Refund_amount", "\"amount\" > 0");
        });
        builder.HasKey(entity => entity.RefundId);
        builder.Property(entity => entity.RefundId).HasColumnName("refund_id").HasColumnType("uuid").IsRequired().ValueGeneratedNever();
        builder.Property(entity => entity.InvoiceId).HasColumnName("invoice_id").HasColumnType("uuid").IsRequired();
        builder.Property(entity => entity.OriginalTransactionId).HasColumnName("original_transaction_id").HasColumnType("uuid").IsRequired();
        builder.Property(entity => entity.RequestedByAccountId).HasColumnName("requested_by_account_id").HasColumnType("uuid").IsRequired();
        builder.Property(entity => entity.Amount).HasColumnName("amount").HasColumnType("numeric(18,2)").IsRequired();
        builder.Property(entity => entity.Reason).HasColumnName("reason").HasColumnType("text").IsRequired();
        builder.Property(entity => entity.Status).HasColumnName("status").HasColumnType("character varying(20)").HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(entity => entity.ProviderRefundId).HasColumnName("provider_refund_id").HasColumnType("character varying(180)").HasMaxLength(180);
        builder.Property(entity => entity.RequestedAt).HasColumnName("requested_at").HasColumnType("timestamp with time zone").IsRequired();
        builder.Property(entity => entity.CompletedAt).HasColumnName("completed_at").HasColumnType("timestamp with time zone");
        builder.HasOne<Invoice>().WithMany().HasForeignKey(entity => entity.InvoiceId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<PaymentTransaction>().WithMany().HasForeignKey(entity => entity.OriginalTransactionId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(entity => entity.ProviderRefundId).IsUnique().HasFilter("\"provider_refund_id\" IS NOT NULL");
    }
}