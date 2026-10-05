using BizConnect.CompanyMembership.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BizConnect.CompanyMembership.Infrastructure.Persistence.Configurations;

public sealed class MembershipApplicationConfiguration : IEntityTypeConfiguration<MembershipApplication>
{
    public void Configure(EntityTypeBuilder<MembershipApplication> builder)
    {
        builder.ToTable("MembershipApplication", table =>
        {
            table.HasCheckConstraint("CK_MembershipApplication_status", "\"status\" IN ('DRAFT', 'SUBMITTED', 'NEED_MORE_INFO', 'APPROVED', 'REJECTED', 'WITHDRAWN')");
        });
        builder.HasKey(entity => entity.ApplicationId);
        builder.Property(entity => entity.ApplicationId).HasColumnName("application_id").HasColumnType("uuid").IsRequired().ValueGeneratedNever();
        builder.Property(entity => entity.TenantId).HasColumnName("tenant_id").HasColumnType("uuid").IsRequired();
        builder.Property(entity => entity.CompanyId).HasColumnName("company_id").HasColumnType("uuid").IsRequired();
        builder.Property(entity => entity.InvitationId).HasColumnName("invitation_id").HasColumnType("uuid");
        builder.Property(entity => entity.RequestedTierId).HasColumnName("requested_tier_id").HasColumnType("uuid");
        builder.Property(entity => entity.ApprovedTierId).HasColumnName("approved_tier_id").HasColumnType("uuid");
        builder.Property(entity => entity.Status).HasColumnName("status").HasColumnType("varchar(30)").HasConversion<string>().IsRequired().HasMaxLength(30);
        builder.Property(entity => entity.SubmittedByAccountId).HasColumnName("submitted_by_account_id").HasColumnType("uuid").IsRequired();
        builder.Property(entity => entity.SubmittedAt).HasColumnName("submitted_at").HasColumnType("timestamptz");
        builder.Property(entity => entity.ReviewedByAccountId).HasColumnName("reviewed_by_account_id").HasColumnType("uuid");
        builder.Property(entity => entity.ReviewedAt).HasColumnName("reviewed_at").HasColumnType("timestamptz");
        builder.Property(entity => entity.DecisionReason).HasColumnName("decision_reason").HasColumnType("text");
        builder.Property(entity => entity.CreatedAt).HasColumnName("created_at").HasColumnType("timestamptz").IsRequired();
        builder.Property(entity => entity.UpdatedAt).HasColumnName("updated_at").HasColumnType("timestamptz").IsRequired();
        builder.Property(entity => entity.Version).HasColumnName("version").HasColumnType("bigint").IsRequired().HasDefaultValue(0L).IsConcurrencyToken();
        builder.HasOne<Company>().WithMany().HasForeignKey(entity => entity.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<MembershipInvitation>().WithMany().HasForeignKey(entity => entity.InvitationId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(entity => entity.InvitationId).IsUnique();
        builder.HasOne<MembershipTier>().WithMany().HasForeignKey(entity => entity.RequestedTierId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<MembershipTier>().WithMany().HasForeignKey(entity => entity.ApprovedTierId).OnDelete(DeleteBehavior.Restrict);
    }
}
