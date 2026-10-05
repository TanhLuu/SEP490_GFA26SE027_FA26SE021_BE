using BizConnect.CompanyMembership.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BizConnect.CompanyMembership.Infrastructure.Persistence.Configurations;

public sealed class MembershipConfiguration : IEntityTypeConfiguration<Membership>
{
    public void Configure(EntityTypeBuilder<Membership> builder)
    {
        builder.ToTable("Membership", table =>
        {
            table.HasCheckConstraint("CK_Membership_source_type", "\"source_type\" IN ('APPLICATION', 'INVITATION', 'ADMIN_IMPORT')");
            table.HasCheckConstraint("CK_Membership_status", "\"status\" IN ('PENDING_FEE', 'ACTIVE', 'SUSPENDED', 'EXPIRED', 'CANCELLED')");
        });
        builder.HasKey(entity => entity.MembershipId);
        builder.Property(entity => entity.MembershipId).HasColumnName("membership_id").HasColumnType("uuid").IsRequired().ValueGeneratedNever();
        builder.Property(entity => entity.TenantId).HasColumnName("tenant_id").HasColumnType("uuid").IsRequired();
        builder.Property(entity => entity.CompanyId).HasColumnName("company_id").HasColumnType("uuid").IsRequired();
        builder.Property(entity => entity.TierId).HasColumnName("tier_id").HasColumnType("uuid").IsRequired();
        builder.Property(entity => entity.SourceType).HasColumnName("source_type").HasColumnType("varchar(20)").HasConversion<string>().IsRequired().HasMaxLength(20);
        builder.Property(entity => entity.SourceId).HasColumnName("source_id").HasColumnType("uuid");
        builder.Property(entity => entity.Status).HasColumnName("status").HasColumnType("varchar(30)").HasConversion<string>().IsRequired().HasMaxLength(30);
        builder.Property(entity => entity.StartsAt).HasColumnName("starts_at").HasColumnType("timestamptz");
        builder.Property(entity => entity.EndsAt).HasColumnName("ends_at").HasColumnType("timestamptz");
        builder.Property(entity => entity.ActivatedAt).HasColumnName("activated_at").HasColumnType("timestamptz");
        builder.Property(entity => entity.BillingInvoiceId).HasColumnName("billing_invoice_id").HasColumnType("uuid");
        builder.Property(entity => entity.CreatedAt).HasColumnName("created_at").HasColumnType("timestamptz").IsRequired();
        builder.Property(entity => entity.UpdatedAt).HasColumnName("updated_at").HasColumnType("timestamptz").IsRequired();
        builder.Property(entity => entity.Version).HasColumnName("version").HasColumnType("bigint").IsRequired().HasDefaultValue(0L).IsConcurrencyToken();
        builder.HasOne<Company>().WithMany().HasForeignKey(entity => entity.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<MembershipTier>().WithMany().HasForeignKey(entity => entity.TierId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(entity => new { entity.TenantId, entity.CompanyId }).IsUnique();
        builder.HasIndex(entity => new { entity.TenantId, entity.Status });
    }
}
