using BizConnect.BillingPayment.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BizConnect.BillingPayment.Infrastructure.Persistence.Configurations;
public sealed class InvoiceLineConfiguration : IEntityTypeConfiguration<InvoiceLine>
{
    public void Configure(EntityTypeBuilder<InvoiceLine> builder)
    {
        builder.ToTable("InvoiceLine", table =>
        {
            table.HasCheckConstraint("CK_InvoiceLine_amounts", "\"quantity\" > 0 AND \"unit_price\" >= 0 AND \"amount\" >= 0");
        });
        builder.HasKey(entity => entity.InvoiceLineId);
        builder.Property(entity => entity.InvoiceLineId).HasColumnName("invoice_line_id").HasColumnType("uuid").IsRequired().ValueGeneratedNever();
        builder.Property(entity => entity.InvoiceId).HasColumnName("invoice_id").HasColumnType("uuid").IsRequired();
        builder.Property(entity => entity.DescriptionSnapshot).HasColumnName("description_snapshot").HasColumnType("character varying(500)").HasMaxLength(500).IsRequired();
        builder.Property(entity => entity.Quantity).HasColumnName("quantity").HasColumnType("numeric(18,4)").IsRequired();
        builder.Property(entity => entity.UnitPrice).HasColumnName("unit_price").HasColumnType("numeric(18,2)").IsRequired();
        builder.Property(entity => entity.Amount).HasColumnName("amount").HasColumnType("numeric(18,2)").IsRequired();
        builder.Property(entity => entity.SourceType).HasColumnName("source_type").HasColumnType("character varying(50)").HasMaxLength(50).IsRequired();
        builder.Property(entity => entity.SourceId).HasColumnName("source_id").HasColumnType("uuid");
        builder.HasOne<Invoice>().WithMany().HasForeignKey(entity => entity.InvoiceId).OnDelete(DeleteBehavior.Restrict);
    }
}
