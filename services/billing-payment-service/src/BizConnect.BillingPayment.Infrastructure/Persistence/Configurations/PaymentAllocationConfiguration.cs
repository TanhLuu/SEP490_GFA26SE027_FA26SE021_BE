using BizConnect.BillingPayment.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BizConnect.BillingPayment.Infrastructure.Persistence.Configurations;
public sealed class PaymentAllocationConfiguration : IEntityTypeConfiguration<PaymentAllocation>
{
    public void Configure(EntityTypeBuilder<PaymentAllocation> builder)
    {
        builder.ToTable("PaymentAllocation", table =>
        {
            table.HasCheckConstraint("CK_PaymentAllocation_allocated_amount", "\"allocated_amount\" > 0");
        });
        builder.HasKey(entity => entity.PaymentAllocationId);
        builder.Property(entity => entity.PaymentAllocationId).HasColumnName("payment_allocation_id").HasColumnType("uuid").IsRequired().ValueGeneratedNever();
        builder.Property(entity => entity.PaymentTransactionId).HasColumnName("payment_transaction_id").HasColumnType("uuid").IsRequired();
        builder.Property(entity => entity.InvoiceId).HasColumnName("invoice_id").HasColumnType("uuid").IsRequired();
        builder.Property(entity => entity.AllocatedAmount).HasColumnName("allocated_amount").HasColumnType("numeric(18,2)").IsRequired();
        builder.Property(entity => entity.AllocatedAt).HasColumnName("allocated_at").HasColumnType("timestamp with time zone").IsRequired();
        builder.HasOne<PaymentTransaction>().WithMany().HasForeignKey(entity => entity.PaymentTransactionId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Invoice>().WithMany().HasForeignKey(entity => entity.InvoiceId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(entity => new { entity.PaymentTransactionId, entity.InvoiceId }).IsUnique();
    }
}
