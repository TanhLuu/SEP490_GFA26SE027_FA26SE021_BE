using BizConnect.CompanyMembership.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BizConnect.CompanyMembership.Infrastructure.Persistence.Configurations;

public sealed class CompanyVisibilityPolicyConfiguration : IEntityTypeConfiguration<CompanyVisibilityPolicy>
{
    public void Configure(EntityTypeBuilder<CompanyVisibilityPolicy> builder)
    {
        builder.ToTable("CompanyVisibilityPolicy", table =>
        {
            table.HasCheckConstraint("CK_CompanyVisibilityPolicy_resource_type", "\"resource_type\" IN ('PROFILE', 'CONTACT', 'PRODUCT_SERVICE', 'CAPABILITY')");
            table.HasCheckConstraint("CK_CompanyVisibilityPolicy_visibility_level", "\"visibility_level\" IN ('PUBLIC', 'ASSOCIATION_MEMBERS', 'CONNECTED_ONLY', 'PRIVATE')");
        });
        builder.HasKey(entity => entity.VisibilityPolicyId);
        builder.Property(entity => entity.VisibilityPolicyId).HasColumnName("visibility_policy_id").HasColumnType("uuid").IsRequired().ValueGeneratedNever();
        builder.Property(entity => entity.CompanyId).HasColumnName("company_id").HasColumnType("uuid").IsRequired();
        builder.Property(entity => entity.ResourceType).HasColumnName("resource_type").HasColumnType("varchar(40)").HasConversion<string>().IsRequired().HasMaxLength(40);
        builder.Property(entity => entity.VisibilityLevel).HasColumnName("visibility_level").HasColumnType("varchar(40)").HasConversion<string>().IsRequired().HasMaxLength(40);
        builder.Property(entity => entity.UpdatedAt).HasColumnName("updated_at").HasColumnType("timestamptz").IsRequired();
        builder.HasOne<Company>().WithMany().HasForeignKey(entity => entity.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(entity => new { entity.CompanyId, entity.ResourceType }).IsUnique();
    }
}
