using BizConnect.BillingPayment.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BizConnect.BillingPayment.Infrastructure.Persistence.Configurations;

public sealed class PaymentReminderConfiguration : IEntityTypeConfiguration<PaymentReminder>
{
    public void Configure(EntityTypeBuilder<PaymentReminder> builder)
    {
        builder.ToTable("PaymentReminder", table =>
        {
            table.HasCheckConstraint("CK_PaymentReminder_reminder_type", "\"reminder_type\" IN ('UPCOMING_DUE', 'DUE', 'OVERDUE')");
            table.HasCheckConstraint("CK_PaymentReminder_status", "\"status\" IN ('SCHEDULED', 'TRIGGERED', 'CANCELLED')");
        });
        builder.HasKey(entity => entity.PaymentReminderId);
        builder.Property(entity => entity.PaymentReminderId).HasColumnName("payment_reminder_id").HasColumnType("uuid").IsRequired().ValueGeneratedNever();
        builder.Property(entity => entity.InvoiceId).HasColumnName("invoice_id").HasColumnType("uuid").IsRequired();
        builder.Property(entity => entity.ReminderType).HasColumnName("reminder_type").HasColumnType("character varying(30)").HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(entity => entity.ScheduledAt).HasColumnName("scheduled_at").HasColumnType("timestamp with time zone").IsRequired();
        builder.Property(entity => entity.TriggeredAt).HasColumnName("triggered_at").HasColumnType("timestamp with time zone");
        builder.Property(entity => entity.Status).HasColumnName("status").HasColumnType("character varying(20)").HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.HasOne<Invoice>().WithMany().HasForeignKey(entity => entity.InvoiceId).OnDelete(DeleteBehavior.Restrict);
    }
}