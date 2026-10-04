using BizConnect.CompanyMembership.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BizConnect.CompanyMembership.Infrastructure.Persistence.Configurations;

public sealed class MembershipRequirementConfiguration : IEntityTypeConfiguration<MembershipRequirement>
{
    public void Configure(EntityTypeBuilder<MembershipRequirement> builder)
    {
        builder.ToTable("MembershipRequirement", table =>
        {
            table.HasCheckConstraint("CK_MembershipRequirement_requirement_type", "\"requirement_type\" IN ('INFORMATION', 'DOCUMENT')");
            table.HasCheckConstraint("CK_MembershipRequirement_status", "\"status\" IN ('ACTIVE', 'INACTIVE')");
        });
        builder.HasKey(entity => entity.MembershipRequirementId);
        builder.Property(entity => entity.MembershipRequirementId).HasColumnName("membership_requirement_id").HasColumnType("uuid").IsRequired().ValueGeneratedNever();
        builder.Property(entity => entity.TenantId).HasColumnName("tenant_id").HasColumnType("uuid").IsRequired();
        builder.Property(entity => entity.Code).HasColumnName("code").HasColumnType("varchar(80)").IsRequired().HasMaxLength(80);
        builder.Property(entity => entity.Name).HasColumnName("name").HasColumnType("varchar(200)").IsRequired().HasMaxLength(200);
        builder.Property(entity => entity.Description).HasColumnName("description").HasColumnType("text");
        builder.Property(entity => entity.RequirementType).HasColumnName("requirement_type").HasColumnType("varchar(20)").HasConversion<string>().IsRequired().HasMaxLength(20);
        builder.Property(entity => entity.IsRequired).HasColumnName("is_required").HasColumnType("boolean").IsRequired();
        builder.Property(entity => entity.Status).HasColumnName("status").HasColumnType("varchar(20)").HasConversion<string>().IsRequired().HasMaxLength(20);
        builder.Property(entity => entity.SortOrder).HasColumnName("sort_order").HasColumnType("integer").IsRequired().HasDefaultValue(0);
        builder.Property(entity => entity.CreatedAt).HasColumnName("created_at").HasColumnType("timestamptz").IsRequired();
        builder.Property(entity => entity.UpdatedAt).HasColumnName("updated_at").HasColumnType("timestamptz").IsRequired();
        builder.Property(entity => entity.Version).HasColumnName("version").HasColumnType("bigint").IsRequired().HasDefaultValue(0L).IsConcurrencyToken();
        builder.HasIndex(entity => new { entity.TenantId, entity.Code }).IsUnique();
    }
}
