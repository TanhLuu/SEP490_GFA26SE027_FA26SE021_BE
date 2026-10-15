using BizConnect.CompanyMembership.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BizConnect.CompanyMembership.Infrastructure.Persistence.Configurations;

public sealed class MembershipInvitationConfiguration : IEntityTypeConfiguration<MembershipInvitation>
{
    public void Configure(EntityTypeBuilder<MembershipInvitation> builder)
    {
        builder.ToTable("MembershipInvitation", table =>
        {
            table.HasCheckConstraint("CK_MembershipInvitation_status", "\"status\" IN ('PENDING', 'ACCEPTED', 'DECLINED', 'CANCELLED', 'EXPIRED')");
        });
        builder.HasKey(entity => entity.InvitationId);
        builder.Property(entity => entity.InvitationId).HasColumnName("invitation_id").HasColumnType("uuid").IsRequired().ValueGeneratedNever();
        builder.Property(entity => entity.TenantId).HasColumnName("tenant_id").HasColumnType("uuid").IsRequired();
        builder.Property(entity => entity.CompanyId).HasColumnName("company_id").HasColumnType("uuid").IsRequired();
        builder.Property(entity => entity.ProposedPackageId).HasColumnName("proposed_package_id").HasColumnType("uuid");
        builder.Property(entity => entity.InvitedByAccountId).HasColumnName("invited_by_account_id").HasColumnType("uuid").IsRequired();
        builder.Property(entity => entity.Status).HasColumnName("status").HasColumnType("varchar(20)").HasConversion<string>().IsRequired().HasMaxLength(20);
        builder.Property(entity => entity.ExpiresAt).HasColumnName("expires_at").HasColumnType("timestamptz");
        builder.Property(entity => entity.RespondedByAccountId).HasColumnName("responded_by_account_id").HasColumnType("uuid");
        builder.Property(entity => entity.RespondedAt).HasColumnName("responded_at").HasColumnType("timestamptz");
        builder.Property(entity => entity.CreatedAt).HasColumnName("created_at").HasColumnType("timestamptz").IsRequired();
        builder.HasOne<Company>().WithMany().HasForeignKey(entity => entity.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<MembershipPackage>().WithMany().HasForeignKey(entity => entity.ProposedPackageId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(entity => new { entity.TenantId, entity.CompanyId, entity.Status });
    }
}
