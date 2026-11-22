using BizConnect.BillingPayment.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BizConnect.BillingPayment.Infrastructure.Persistence.Configurations;
public sealed class InvoiceConfiguration : IEntityTypeConfiguration<Invoice>
{
    public void Configure(EntityTypeBuilder<Invoice> builder)
    {
        builder.ToTable("Invoice", table =>
        {
            table.HasCheckConstraint("CK_Invoice_payer_type", "\"payer_type\" IN ('TENANT', 'COMPANY')");
            table.HasCheckConstraint("CK_Invoice_payee_type", "\"payee_type\" IN ('PLATFORM', 'TENANT')");
            table.HasCheckConstraint("CK_Invoice_source_type", "\"source_type\" IN ('PLATFORM_SUBSCRIPTION', 'MEMBERSHIP_FEE', 'EVENT_FEE')");
            table.HasCheckConstraint("CK_Invoice_status", "\"status\" IN ('DRAFT', 'ISSUED', 'PAID', 'VOID')");
            table.HasCheckConstraint("CK_Invoice_amounts", "\"subtotal\" >= 0 AND \"total_amount\" >= 0 AND \"paid_amount\" >= 0");
            table.HasCheckConstraint("CK_Invoice_full_settlement", "(\"status\" = 'PAID' AND \"paid_amount\" = \"total_amount\") OR (\"status\" <> 'PAID' AND \"paid_amount\" = 0)");
            table.HasCheckConstraint("CK_Invoice_discount", "\"discount_amount\" >= 0 AND \"total_amount\" = \"subtotal\" - \"discount_amount\" AND " + "((\"discount_amount\" = 0 AND \"discount_description\" IS NULL AND \"discount_source_id\" IS NULL) OR " + "(\"discount_amount\" > 0 AND \"discount_description\" IS NOT NULL AND \"discount_source_id\" IS NOT NULL))");
            table.HasCheckConstraint("CK_Invoice_charge_parties", "(\"source_type\" = 'PLATFORM_SUBSCRIPTION' AND \"payer_type\" = 'TENANT' AND \"payee_type\" = 'PLATFORM' AND \"payee_id\" IS NULL) OR (\"source_type\" IN ('MEMBERSHIP_FEE','EVENT_FEE') AND \"payer_type\" = 'COMPANY' AND \"payee_type\" = 'TENANT' AND \"payee_id\" IS NOT NULL)");
        });
        builder.HasKey(entity => entity.InvoiceId);
        builder.Property(entity => entity.InvoiceId).HasColumnName("invoice_id").HasColumnType("uuid").IsRequired().ValueGeneratedNever();
        builder.Property(entity => entity.TenantId).HasColumnName("tenant_id").HasColumnType("uuid").IsRequired();
        builder.Property(entity => entity.PayerType).HasColumnName("payer_type").HasColumnType("character varying(20)").HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(entity => entity.PayerId).HasColumnName("payer_id").HasColumnType("uuid").IsRequired();
        builder.Property(entity => entity.PayeeType).HasColumnName("payee_type").HasColumnType("character varying(20)").HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(entity => entity.PayeeId).HasColumnName("payee_id").HasColumnType("uuid");
        builder.Property(entity => entity.SourceType).HasColumnName("source_type").HasColumnType("character varying(40)").HasConversion<string>().HasMaxLength(40).IsRequired();
        builder.Property(entity => entity.SourceId).HasColumnName("source_id").HasColumnType("uuid").IsRequired();
        builder.Property(entity => entity.InvoiceNumber).HasColumnName("invoice_number").HasColumnType("character varying(80)").HasMaxLength(80).IsRequired();
        builder.Property(entity => entity.Description).HasColumnName("description").HasMaxLength(200).IsRequired();
        builder.Property(entity => entity.PriceSourceType).HasColumnName("price_source_type").HasMaxLength(50).IsRequired();
        builder.Property(entity => entity.PriceSourceId).HasColumnName("price_source_id").HasColumnType("uuid");
        builder.Property(entity => entity.Subtotal).HasColumnName("subtotal").HasColumnType("numeric(18,2)").IsRequired();
        builder.Property(entity => entity.DiscountAmount).HasColumnName("discount_amount").HasColumnType("numeric(18,2)").IsRequired().HasDefaultValue(0m);
        builder.Property(entity => entity.DiscountDescription).HasColumnName("discount_description").HasColumnType("character varying(200)").HasMaxLength(200);
        builder.Property(entity => entity.DiscountSourceId).HasColumnName("discount_source_id").HasColumnType("uuid");
        builder.Property(entity => entity.TotalAmount).HasColumnName("total_amount").HasColumnType("numeric(18,2)").IsRequired();
        builder.Property(entity => entity.PaidAmount).HasColumnName("paid_amount").HasColumnType("numeric(18,2)").IsRequired().HasDefaultValue(0m);
        builder.Property(entity => entity.Status).HasColumnName("status").HasColumnType("character varying(30)").HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(entity => entity.IssuedAt).HasColumnName("issued_at").HasColumnType("timestamp with time zone");
        builder.Property(entity => entity.DueAt).HasColumnName("due_at").HasColumnType("timestamp with time zone");
        builder.Property(entity => entity.PaidAt).HasColumnName("paid_at").HasColumnType("timestamp with time zone");
        builder.Property(entity => entity.CreatedAt).HasColumnName("created_at").HasColumnType("timestamp with time zone").IsRequired();
        builder.Property(entity => entity.UpdatedAt).HasColumnName("updated_at").HasColumnType("timestamp with time zone").IsRequired();
        builder.Property(entity => entity.Version).HasColumnName("version").HasColumnType("bigint").IsRequired().HasDefaultValue(0L).IsConcurrencyToken();
        builder.HasIndex(entity => entity.InvoiceNumber).IsUnique();
        builder.HasIndex(entity => new { entity.TenantId, entity.Status });
        builder.HasIndex(entity => new { entity.PayerType, entity.PayerId, entity.Status });
        builder.HasIndex(entity => new { entity.PayeeType, entity.PayeeId, entity.Status });
    }
}
