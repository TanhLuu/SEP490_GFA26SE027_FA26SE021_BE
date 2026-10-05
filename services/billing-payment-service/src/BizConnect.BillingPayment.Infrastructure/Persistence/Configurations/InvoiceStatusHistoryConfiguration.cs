using BizConnect.BillingPayment.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BizConnect.BillingPayment.Infrastructure.Persistence.Configurations;

public sealed class InvoiceStatusHistoryConfiguration : IEntityTypeConfiguration<InvoiceStatusHistory>
{
    public void Configure(EntityTypeBuilder<InvoiceStatusHistory> builder)
    {
        builder.ToTable("InvoiceStatusHistory", table =>
        {
            table.HasCheckConstraint("CK_InvoiceStatusHistory_from_status", "\"from_status\" IS NULL OR \"from_status\" IN ('DRAFT', 'ISSUED', 'PARTIALLY_PAID', 'PAID', 'OVERDUE', 'VOID', 'REFUNDED')");
            table.HasCheckConstraint("CK_InvoiceStatusHistory_to_status", "\"to_status\" IN ('DRAFT', 'ISSUED', 'PARTIALLY_PAID', 'PAID', 'OVERDUE', 'VOID', 'REFUNDED')");
            table.HasCheckConstraint("CK_InvoiceStatusHistory_changed_by_type", "\"changed_by_type\" IN ('SYSTEM', 'ACCOUNT', 'PROVIDER')");
        });
        builder.HasKey(entity => entity.InvoiceStatusHistoryId);
        builder.Property(entity => entity.InvoiceStatusHistoryId).HasColumnName("invoice_status_history_id").HasColumnType("uuid").IsRequired().ValueGeneratedNever();
        builder.Property(entity => entity.InvoiceId).HasColumnName("invoice_id").HasColumnType("uuid").IsRequired();
        builder.Property(entity => entity.FromStatus).HasColumnName("from_status").HasColumnType("character varying(30)").HasConversion<string>().HasMaxLength(30);
        builder.Property(entity => entity.ToStatus).HasColumnName("to_status").HasColumnType("character varying(30)").HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(entity => entity.Reason).HasColumnName("reason").HasColumnType("text");
        builder.Property(entity => entity.ChangedByType).HasColumnName("changed_by_type").HasColumnType("character varying(20)").HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(entity => entity.ChangedById).HasColumnName("changed_by_id").HasColumnType("uuid");
        builder.Property(entity => entity.ChangedAt).HasColumnName("changed_at").HasColumnType("timestamp with time zone").IsRequired();
        builder.HasOne<Invoice>().WithMany().HasForeignKey(entity => entity.InvoiceId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(entity => new { entity.InvoiceId, entity.ChangedAt });
    }
}