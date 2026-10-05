using BizConnect.CompanyMembership.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BizConnect.CompanyMembership.Infrastructure.Persistence.Configurations;

public sealed class OrganizationUnitConfiguration : IEntityTypeConfiguration<OrganizationUnit>
{
    public void Configure(EntityTypeBuilder<OrganizationUnit> builder)
    {
        builder.ToTable("OrganizationUnit", table =>
        {
            table.HasCheckConstraint("CK_OrganizationUnit_status", "\"status\" IN ('ACTIVE', 'INACTIVE', 'ARCHIVED')");
        });
        builder.HasKey(entity => entity.OrganizationUnitId);
        builder.Property(entity => entity.OrganizationUnitId).HasColumnName("organization_unit_id").HasColumnType("uuid").IsRequired().ValueGeneratedNever();
        builder.Property(entity => entity.TenantId).HasColumnName("tenant_id").HasColumnType("uuid").IsRequired();
        builder.Property(entity => entity.UnitTypeId).HasColumnName("unit_type_id").HasColumnType("uuid").IsRequired();
        builder.Property(entity => entity.ParentUnitId).HasColumnName("parent_unit_id").HasColumnType("uuid");
        builder.Property(entity => entity.Name).HasColumnName("name").HasColumnType("varchar(200)").IsRequired().HasMaxLength(200);
        builder.Property(entity => entity.Description).HasColumnName("description").HasColumnType("text");
        builder.Property(entity => entity.Status).HasColumnName("status").HasColumnType("varchar(20)").HasConversion<string>().IsRequired().HasMaxLength(20);
        builder.Property(entity => entity.CreatedAt).HasColumnName("created_at").HasColumnType("timestamptz").IsRequired();
        builder.HasOne<OrganizationUnitType>().WithMany().HasForeignKey(entity => entity.UnitTypeId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<OrganizationUnit>().WithMany().HasForeignKey(entity => entity.ParentUnitId).OnDelete(DeleteBehavior.Restrict);
    }
}
