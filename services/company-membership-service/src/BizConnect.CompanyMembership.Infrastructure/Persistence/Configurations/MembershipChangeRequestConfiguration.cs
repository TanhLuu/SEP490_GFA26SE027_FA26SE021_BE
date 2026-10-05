using BizConnect.CompanyMembership.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BizConnect.CompanyMembership.Infrastructure.Persistence.Configurations;

public sealed class MembershipChangeRequestConfiguration : IEntityTypeConfiguration<MembershipChangeRequest>
{
    public void Configure(EntityTypeBuilder<MembershipChangeRequest> builder)
    {
        builder.ToTable("MembershipChangeRequest", table =>
        {
            table.HasCheckConstraint("CK_MembershipChangeRequest_request_type", "\"request_type\" IN ('UPGRADE_TIER', 'DOWNGRADE_TIER', 'LEAVE_ASSOCIATION', 'REACTIVATE')");
            table.HasCheckConstraint("CK_MembershipChangeRequest_status", "\"status\" IN ('PENDING', 'APPROVED', 'REJECTED', 'CANCELLED')");
        });
        builder.HasKey(entity => entity.ChangeRequestId);
        builder.Property(entity => entity.ChangeRequestId).HasColumnName("change_request_id").HasColumnType("uuid").IsRequired().ValueGeneratedNever();
        builder.Property(entity => entity.MembershipId).HasColumnName("membership_id").HasColumnType("uuid").IsRequired();
        builder.Property(entity => entity.RequestType).HasColumnName("request_type").HasColumnType("varchar(30)").HasConversion<string>().IsRequired().HasMaxLength(30);
        builder.Property(entity => entity.RequestedTierId).HasColumnName("requested_tier_id").HasColumnType("uuid");
        builder.Property(entity => entity.RequestedByAccountId).HasColumnName("requested_by_account_id").HasColumnType("uuid").IsRequired();
        builder.Property(entity => entity.Reason).HasColumnName("reason").HasColumnType("text");
        builder.Property(entity => entity.Status).HasColumnName("status").HasColumnType("varchar(20)").HasConversion<string>().IsRequired().HasMaxLength(20);
        builder.Property(entity => entity.ReviewedByAccountId).HasColumnName("reviewed_by_account_id").HasColumnType("uuid");
        builder.Property(entity => entity.ReviewedAt).HasColumnName("reviewed_at").HasColumnType("timestamptz");
        builder.Property(entity => entity.CreatedAt).HasColumnName("created_at").HasColumnType("timestamptz").IsRequired();
        builder.HasOne<Membership>().WithMany().HasForeignKey(entity => entity.MembershipId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<MembershipTier>().WithMany().HasForeignKey(entity => entity.RequestedTierId).OnDelete(DeleteBehavior.Restrict);
    }
}
