using BizConnect.CompanyMembership.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BizConnect.CompanyMembership.Infrastructure.Persistence.Configurations;

public sealed class OrganizationUnitMembershipConfiguration : IEntityTypeConfiguration<OrganizationUnitMembership>
{
    public void Configure(EntityTypeBuilder<OrganizationUnitMembership> builder)
    {
        builder.ToTable("OrganizationUnitMembership", table =>
        {
            table.HasCheckConstraint("CK_OrganizationUnitMembership_status", "\"status\" IN ('ACTIVE', 'LEFT')");
        });
        builder.HasKey(entity => new { entity.OrganizationUnitId, entity.MembershipId });
        builder.Property(entity => entity.OrganizationUnitId).HasColumnName("organization_unit_id").HasColumnType("uuid").IsRequired().ValueGeneratedNever();
        builder.Property(entity => entity.MembershipId).HasColumnName("membership_id").HasColumnType("uuid").IsRequired().ValueGeneratedNever();
        builder.Property(entity => entity.JoinedAt).HasColumnName("joined_at").HasColumnType("timestamptz").IsRequired();
        builder.Property(entity => entity.LeftAt).HasColumnName("left_at").HasColumnType("timestamptz");
        builder.Property(entity => entity.Status).HasColumnName("status").HasColumnType("varchar(20)").HasConversion<string>().IsRequired().HasMaxLength(20);
        builder.HasOne<OrganizationUnit>().WithMany().HasForeignKey(entity => entity.OrganizationUnitId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Membership>().WithMany().HasForeignKey(entity => entity.MembershipId).OnDelete(DeleteBehavior.Restrict);
    }
}
