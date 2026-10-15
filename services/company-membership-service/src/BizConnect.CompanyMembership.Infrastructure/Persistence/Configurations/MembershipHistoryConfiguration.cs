using BizConnect.CompanyMembership.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BizConnect.CompanyMembership.Infrastructure.Persistence.Configurations;

public sealed class MembershipHistoryConfiguration : IEntityTypeConfiguration<MembershipHistory>
{
    public void Configure(EntityTypeBuilder<MembershipHistory> builder)
    {
        builder.ToTable("MembershipHistory", table =>
        {
            table.HasCheckConstraint("CK_MembershipHistory_from_status", "\"from_status\" IN ('PENDING_FEE', 'ACTIVE', 'SUSPENDED', 'EXPIRED', 'CANCELLED')");
            table.HasCheckConstraint("CK_MembershipHistory_to_status", "\"to_status\" IN ('PENDING_FEE', 'ACTIVE', 'SUSPENDED', 'EXPIRED', 'CANCELLED')");
        });
        builder.HasKey(entity => entity.HistoryId);
        builder.Property(entity => entity.HistoryId).HasColumnName("history_id").HasColumnType("uuid").IsRequired().ValueGeneratedNever();
        builder.Property(entity => entity.MembershipId).HasColumnName("membership_id").HasColumnType("uuid").IsRequired();
        builder.Property(entity => entity.EventType).HasColumnName("event_type").HasColumnType("varchar(50)").IsRequired().HasMaxLength(50);
        builder.Property(entity => entity.FromStatus).HasColumnName("from_status").HasColumnType("varchar(30)").HasConversion<string>().HasMaxLength(30);
        builder.Property(entity => entity.ToStatus).HasColumnName("to_status").HasColumnType("varchar(30)").HasConversion<string>().HasMaxLength(30);
        builder.Property(entity => entity.FromPackageId).HasColumnName("from_package_id").HasColumnType("uuid");
        builder.Property(entity => entity.ToPackageId).HasColumnName("to_package_id").HasColumnType("uuid");
        builder.Property(entity => entity.Reason).HasColumnName("reason").HasColumnType("text");
        builder.Property(entity => entity.ChangedByAccountId).HasColumnName("changed_by_account_id").HasColumnType("uuid");
        builder.Property(entity => entity.OccurredAt).HasColumnName("occurred_at").HasColumnType("timestamptz").IsRequired();
        builder.HasOne<Membership>().WithMany().HasForeignKey(entity => entity.MembershipId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<MembershipPackage>().WithMany().HasForeignKey(entity => entity.FromPackageId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<MembershipPackage>().WithMany().HasForeignKey(entity => entity.ToPackageId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(entity => new { entity.MembershipId, entity.OccurredAt });
    }
}
