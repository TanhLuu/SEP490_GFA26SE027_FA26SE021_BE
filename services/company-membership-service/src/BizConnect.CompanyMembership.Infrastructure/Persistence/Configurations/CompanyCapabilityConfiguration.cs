using BizConnect.CompanyMembership.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BizConnect.CompanyMembership.Infrastructure.Persistence.Configurations;

public sealed class CompanyCapabilityConfiguration : IEntityTypeConfiguration<CompanyCapability>
{
    public void Configure(EntityTypeBuilder<CompanyCapability> builder)
    {
        builder.ToTable("CompanyCapability", table =>
        {
            table.HasCheckConstraint("CK_CompanyCapability_visibility_level", "\"visibility_level\" IN ('PUBLIC', 'ASSOCIATION_MEMBERS', 'CONNECTED_ONLY', 'PRIVATE')");
            table.HasCheckConstraint("CK_CompanyCapability_status", "\"status\" IN ('ACTIVE', 'ARCHIVED')");
        });
        builder.HasKey(entity => entity.CapabilityId);
        builder.Property(entity => entity.CapabilityId).HasColumnName("capability_id").HasColumnType("uuid").IsRequired().ValueGeneratedNever();
        builder.Property(entity => entity.CompanyId).HasColumnName("company_id").HasColumnType("uuid").IsRequired();
        builder.Property(entity => entity.Name).HasColumnName("name").HasColumnType("varchar(200)").IsRequired().HasMaxLength(200);
        builder.Property(entity => entity.Description).HasColumnName("description").HasColumnType("text").IsRequired();
        builder.Property(entity => entity.VisibilityLevel).HasColumnName("visibility_level").HasColumnType("varchar(40)").HasConversion<string>().IsRequired().HasMaxLength(40);
        builder.Property(entity => entity.Status).HasColumnName("status").HasColumnType("varchar(20)").HasConversion<string>().IsRequired().HasMaxLength(20);
        builder.Property(entity => entity.CreatedAt).HasColumnName("created_at").HasColumnType("timestamptz").IsRequired();
        builder.Property(entity => entity.UpdatedAt).HasColumnName("updated_at").HasColumnType("timestamptz").IsRequired();
        builder.HasOne<Company>().WithMany().HasForeignKey(entity => entity.CompanyId).OnDelete(DeleteBehavior.Restrict);
    }
}
