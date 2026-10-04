using BizConnect.BillingPayment.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BizConnect.BillingPayment.Infrastructure.Persistence.Configurations;

public sealed class ReceiptConfiguration : IEntityTypeConfiguration<Receipt>
{
    public void Configure(EntityTypeBuilder<Receipt> builder)
    {
        builder.ToTable("Receipt", table =>
        {
        });
        builder.HasKey(entity => entity.ReceiptId);
        builder.Property(entity => entity.ReceiptId).HasColumnName("receipt_id").HasColumnType("uuid").IsRequired().ValueGeneratedNever();
        builder.Property(entity => entity.InvoiceId).HasColumnName("invoice_id").HasColumnType("uuid").IsRequired();
        builder.Property(entity => entity.PaymentTransactionId).HasColumnName("payment_transaction_id").HasColumnType("uuid").IsRequired();
        builder.Property(entity => entity.ReceiptNumber).HasColumnName("receipt_number").HasColumnType("character varying(80)").HasMaxLength(80).IsRequired();
        builder.Property(entity => entity.IssuedAt).HasColumnName("issued_at").HasColumnType("timestamp with time zone").IsRequired();
        builder.Property(entity => entity.ObjectKey).HasColumnName("object_key").HasColumnType("character varying(500)").HasMaxLength(500);
        builder.HasOne<Invoice>().WithMany().HasForeignKey(entity => entity.InvoiceId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<PaymentTransaction>().WithMany().HasForeignKey(entity => entity.PaymentTransactionId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(entity => entity.ReceiptNumber).IsUnique();
    }
}