using BizConnect.CompanyMembership.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BizConnect.CompanyMembership.Infrastructure.Persistence.Configurations;
public sealed class MembershipPackageConfiguration : IEntityTypeConfiguration<MembershipPackage>
{
    public void Configure(EntityTypeBuilder<MembershipPackage> builder)
    {
        builder.ToTable("MembershipPackage", table =>
        {
            table.HasCheckConstraint("CK_MembershipPackage_status", "\"status\" IN ('ACTIVE', 'INACTIVE')");
        });
        builder.Property(x => x.Price).HasColumnName("price").HasPrecision(18, 2);
        builder.ToTable("MembershipPackage", t =>
        {
            t.HasCheckConstraint("CK_MembershipPackage_payable_price", "price IS NULL OR (price BETWEEN 1000 AND 50000000 AND price = round(price,0))");
        });
        builder.Property(x => x.BillingCycle).HasColumnName("billing_cycle").HasMaxLength(20);
        builder.Property(x => x.CurrentVersion).HasColumnName("current_version");
        builder.Property(x => x.CurrentVersionId).HasColumnName("current_version_id");
        builder.HasKey(entity => entity.PackageId);
        builder.Property(entity => entity.PackageId).HasColumnName("package_id").HasColumnType("uuid").IsRequired().ValueGeneratedNever();
        builder.Property(entity => entity.TenantId).HasColumnName("tenant_id").HasColumnType("uuid").IsRequired();
        builder.Property(entity => entity.Code).HasColumnName("code").HasColumnType("varchar(80)").IsRequired().HasMaxLength(80);
        builder.Property(entity => entity.Name).HasColumnName("name").HasColumnType("varchar(150)").IsRequired().HasMaxLength(150);
        builder.Property(entity => entity.Description).HasColumnName("description").HasColumnType("text");
        builder.Property(entity => entity.Status).HasColumnName("status").HasColumnType("varchar(20)").HasConversion<string>().IsRequired().HasMaxLength(20);
        builder.Property(entity => entity.CreatedAt).HasColumnName("created_at").HasColumnType("timestamptz").IsRequired();
        builder.Property(entity => entity.UpdatedAt).HasColumnName("updated_at").HasColumnType("timestamptz").IsRequired();
        builder.HasIndex(entity => new { entity.TenantId, entity.Code }).IsUnique();
    }
}
