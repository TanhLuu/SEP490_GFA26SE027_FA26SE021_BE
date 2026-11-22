using BizConnect.BillingPayment.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BizConnect.BillingPayment.Infrastructure.Persistence.Configurations;
public sealed class PaymentTransactionConfiguration : IEntityTypeConfiguration<PaymentTransaction>
{
    public void Configure(EntityTypeBuilder<PaymentTransaction> builder)
    {
        builder.ToTable("PaymentTransaction", table =>
        {
            table.HasCheckConstraint("CK_PaymentTransaction_transaction_type", "\"transaction_type\" IN ('PAYMENT')");
            table.HasCheckConstraint("CK_PaymentTransaction_status", "\"status\" IN ('PENDING', 'SUCCEEDED', 'FAILED', 'REVERSED')");
            table.HasCheckConstraint("CK_PaymentTransaction_amount", "\"amount\" > 0");
        });
        builder.HasKey(entity => entity.PaymentTransactionId);
        builder.Property(entity => entity.PaymentTransactionId).HasColumnName("payment_transaction_id").HasColumnType("uuid").IsRequired().ValueGeneratedNever();
        builder.Property(entity => entity.InvoiceId).HasColumnName("invoice_id").HasColumnType("uuid").IsRequired();
        builder.HasOne<Invoice>().WithMany().HasForeignKey(entity => entity.InvoiceId).OnDelete(DeleteBehavior.Restrict);
        builder.Property(entity => entity.PaymentIntentId).HasColumnName("payment_intent_id").HasColumnType("uuid");
        builder.Property(entity => entity.PayoutAccountId).HasColumnName("payout_account_id").HasColumnType("uuid").IsRequired();
        builder.Property(entity => entity.ProviderTransactionId).HasColumnName("provider_transaction_id").HasColumnType("character varying(180)").HasMaxLength(180);
        builder.Property(entity => entity.TransactionType).HasColumnName("transaction_type").HasColumnType("character varying(20)").HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(entity => entity.Amount).HasColumnName("amount").HasColumnType("numeric(18,2)").IsRequired();
        builder.Property(entity => entity.Status).HasColumnName("status").HasColumnType("character varying(20)").HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(entity => entity.OccurredAt).HasColumnName("occurred_at").HasColumnType("timestamp with time zone");
        builder.Property(entity => entity.VerifiedAt).HasColumnName("verified_at").HasColumnType("timestamp with time zone");
        builder.Property(entity => entity.CreatedAt).HasColumnName("created_at").HasColumnType("timestamp with time zone").IsRequired();
        builder.HasOne<PaymentIntent>().WithMany().HasForeignKey(entity => entity.PaymentIntentId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<PayoutAccount>().WithMany().HasForeignKey(entity => entity.PayoutAccountId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(entity => entity.ProviderTransactionId).IsUnique().HasFilter("\"provider_transaction_id\" IS NOT NULL");
        builder.HasIndex(entity => new { entity.Status, entity.CreatedAt });
    }
}
