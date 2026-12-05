using BizConnect.BillingPayment.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BizConnect.BillingPayment.Infrastructure.Persistence.Configurations;
public sealed class EventFeeRefundConfiguration : IEntityTypeConfiguration<EventFeeRefund>
{
    public void Configure(EntityTypeBuilder<EventFeeRefund> b)
    {
        b.ToTable("EventFeeRefund", t =>
        {
            t.HasCheckConstraint("CK_EventFeeRefund_status", "status IN ('CONFIRMED', 'REVOKED')");
            t.HasCheckConstraint("CK_EventFeeRefund_amount", "amount > 0");
            t.HasCheckConstraint("CK_EventFeeRefund_revoked", "(status = 'REVOKED') = (revoked_at IS NOT NULL AND revoked_by IS NOT NULL AND revoke_reason IS NOT NULL)");
        });
        b.HasKey(x => x.EventFeeRefundId);
        b.Property(x => x.EventFeeRefundId).HasColumnName("event_fee_refund_id").ValueGeneratedNever();
        b.Property(x => x.InvoiceId).HasColumnName("invoice_id").IsRequired();
        b.Property(x => x.TenantId).HasColumnName("tenant_id").IsRequired();
        b.Property(x => x.RegistrationId).HasColumnName("registration_id").IsRequired();
        b.Property(x => x.Amount).HasColumnName("amount").HasColumnType("numeric(18,2)").IsRequired();
        b.Property(x => x.RefundedOn).HasColumnName("refunded_on").IsRequired();
        b.Property(x => x.Note).HasColumnName("note").HasMaxLength(500);
        b.Property(x => x.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(20).IsRequired();
        b.Property(x => x.ConfirmedBy).HasColumnName("confirmed_by").IsRequired();
        b.Property(x => x.ConfirmedAt).HasColumnName("confirmed_at").IsRequired();
        b.Property(x => x.RevokedBy).HasColumnName("revoked_by");
        b.Property(x => x.RevokedAt).HasColumnName("revoked_at");
        b.Property(x => x.RevokeReason).HasColumnName("revoke_reason").HasMaxLength(500);
        b.HasOne<Invoice>().WithMany().HasForeignKey(x => x.InvoiceId).OnDelete(DeleteBehavior.Restrict);
        // One confirmed statement per invoice; revoked ones stay as history.
        b.HasIndex(x => x.InvoiceId, "IX_EventFeeRefund_invoice_confirmed").IsUnique().HasFilter("status = 'CONFIRMED'");
        b.HasIndex(x => new { x.TenantId, x.RegistrationId });
    }
}
