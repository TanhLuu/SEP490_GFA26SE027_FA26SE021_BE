using BizConnect.CompanyMembership.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BizConnect.CompanyMembership.Infrastructure.Persistence.Configurations;

public sealed class OrganizationUnitTypeConfiguration : IEntityTypeConfiguration<OrganizationUnitType>
{
    public void Configure(EntityTypeBuilder<OrganizationUnitType> builder)
    {
        builder.ToTable("OrganizationUnitType", table =>
        {
            table.HasCheckConstraint("CK_OrganizationUnitType_status", "\"status\" IN ('ACTIVE', 'INACTIVE')");
        });
        builder.HasKey(entity => entity.UnitTypeId);
        builder.Property(entity => entity.UnitTypeId).HasColumnName("unit_type_id").HasColumnType("uuid").IsRequired().ValueGeneratedNever();
        builder.Property(entity => entity.TenantId).HasColumnName("tenant_id").HasColumnType("uuid").IsRequired();
        builder.Property(entity => entity.Code).HasColumnName("code").HasColumnType("varchar(80)").IsRequired().HasMaxLength(80);
        builder.Property(entity => entity.Name).HasColumnName("name").HasColumnType("varchar(150)").IsRequired().HasMaxLength(150);
        builder.Property(entity => entity.Description).HasColumnName("description").HasColumnType("text");
        builder.Property(entity => entity.Status).HasColumnName("status").HasColumnType("varchar(20)").HasConversion<string>().IsRequired().HasMaxLength(20);
        builder.HasIndex(entity => new { entity.TenantId, entity.Code }).IsUnique();
    }
}
