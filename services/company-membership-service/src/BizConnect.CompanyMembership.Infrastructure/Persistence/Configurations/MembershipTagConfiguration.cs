using BizConnect.CompanyMembership.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BizConnect.CompanyMembership.Infrastructure.Persistence.Configurations;

public sealed class MembershipTagConfiguration : IEntityTypeConfiguration<MembershipTag>
{
    public void Configure(EntityTypeBuilder<MembershipTag> builder)
    {
        builder.ToTable("MembershipTag", table =>
        {
            table.HasCheckConstraint("CK_MembershipTag_status", "\"status\" IN ('ACTIVE', 'INACTIVE')");
        });
        builder.HasKey(entity => entity.MembershipTagId);
        builder.Property(entity => entity.MembershipTagId).HasColumnName("membership_tag_id").HasColumnType("uuid").IsRequired().ValueGeneratedNever();
        builder.Property(entity => entity.TenantId).HasColumnName("tenant_id").HasColumnType("uuid").IsRequired();
        builder.Property(entity => entity.Name).HasColumnName("name").HasColumnType("varchar(100)").IsRequired().HasMaxLength(100);
        builder.Property(entity => entity.Description).HasColumnName("description").HasColumnType("text");
        builder.Property(entity => entity.Status).HasColumnName("status").HasColumnType("varchar(20)").HasConversion<string>().IsRequired().HasMaxLength(20);
        builder.Property(entity => entity.CreatedAt).HasColumnName("created_at").HasColumnType("timestamptz").IsRequired();
        builder.Property(entity => entity.UpdatedAt).HasColumnName("updated_at").HasColumnType("timestamptz").IsRequired();
        builder.Property(entity => entity.Version).HasColumnName("version").HasColumnType("bigint").IsRequired().HasDefaultValue(0L).IsConcurrencyToken();
        builder.HasIndex(entity => new { entity.TenantId, entity.Name }).IsUnique();
    }
}
