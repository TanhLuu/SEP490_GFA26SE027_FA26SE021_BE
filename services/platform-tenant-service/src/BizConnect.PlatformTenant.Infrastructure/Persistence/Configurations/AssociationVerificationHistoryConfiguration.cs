using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using BizConnect.PlatformTenant.Domain.Entities;

namespace BizConnect.PlatformTenant.Infrastructure.Persistence.Configurations;

public sealed class AssociationVerificationHistoryConfiguration : IEntityTypeConfiguration<AssociationVerificationHistory>
{
    public void Configure(EntityTypeBuilder<AssociationVerificationHistory> b)
    {
        b.ToTable("association_verification_history", t => t.HasCheckConstraint("ck_association_verification_history_status", "to_status IN ('DRAFT', 'SUBMITTED', 'NEED_MORE_INFO', 'APPROVED', 'REJECTED', 'CANCELLED')"));
        b.HasKey(x => x.HistoryId);
        b.Property(x => x.HistoryId).HasColumnName("history_id").ValueGeneratedNever();
        b.Property(x => x.VerificationId).HasColumnName("verification_id");
        b.Property(x => x.FromStatus).HasColumnName("from_status").HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.ToStatus).HasColumnName("to_status").HasConversion<string>().HasMaxLength(20).IsRequired();
        b.Property(x => x.Reason).HasColumnName("reason").HasMaxLength(1000);
        b.Property(x => x.ChangedByAccountId).HasColumnName("changed_by_account_id");
        b.Property(x => x.ChangedAt).HasColumnName("changed_at").HasColumnType("timestamp with time zone");
        b.HasOne<AssociationVerification>().WithMany().HasForeignKey(x => x.VerificationId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => new { x.VerificationId, x.ChangedAt });
    }
}
