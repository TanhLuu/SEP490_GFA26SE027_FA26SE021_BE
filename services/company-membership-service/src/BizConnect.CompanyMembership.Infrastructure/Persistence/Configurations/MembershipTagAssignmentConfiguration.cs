using BizConnect.CompanyMembership.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BizConnect.CompanyMembership.Infrastructure.Persistence.Configurations;

public sealed class MembershipTagAssignmentConfiguration : IEntityTypeConfiguration<MembershipTagAssignment>
{
    public void Configure(EntityTypeBuilder<MembershipTagAssignment> builder)
    {
        builder.ToTable("MembershipTagAssignment");
        builder.HasKey(entity => new { entity.MembershipId, entity.MembershipTagId });
        builder.Property(entity => entity.MembershipId).HasColumnName("membership_id").HasColumnType("uuid").IsRequired().ValueGeneratedNever();
        builder.Property(entity => entity.MembershipTagId).HasColumnName("membership_tag_id").HasColumnType("uuid").IsRequired().ValueGeneratedNever();
        builder.Property(entity => entity.AssignedByAccountId).HasColumnName("assigned_by_account_id").HasColumnType("uuid").IsRequired();
        builder.Property(entity => entity.AssignedAt).HasColumnName("assigned_at").HasColumnType("timestamptz").IsRequired();
        builder.HasOne<Membership>().WithMany().HasForeignKey(entity => entity.MembershipId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<MembershipTag>().WithMany().HasForeignKey(entity => entity.MembershipTagId).OnDelete(DeleteBehavior.Restrict);
    }
}
