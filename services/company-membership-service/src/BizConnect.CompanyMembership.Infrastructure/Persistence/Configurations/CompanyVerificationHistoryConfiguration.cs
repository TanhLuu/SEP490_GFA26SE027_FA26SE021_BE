using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.Protection;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BizConnect.CompanyMembership.Infrastructure.Persistence.Configurations;

public sealed class CompanyVerificationHistoryConfiguration : IEntityTypeConfiguration<CompanyVerificationHistory>
{
    public void Configure(EntityTypeBuilder<CompanyVerificationHistory> builder)
    {
        const string statuses = "'AWAITING_OWNER', 'SUBMITTED', 'APPROVED', 'REJECTED', 'CANCELLED'";
        builder.ToTable("CompanyVerificationHistory", table =>
        {
            table.HasCheckConstraint("CK_CompanyVerificationHistory_from_status", $"\"from_status\" IN ({statuses})");
            table.HasCheckConstraint("CK_CompanyVerificationHistory_to_status", $"\"to_status\" IN ({statuses})");
        });
        builder.HasKey(entity => entity.HistoryId);
        builder.Property(entity => entity.HistoryId).HasColumnName("history_id").HasColumnType("uuid").ValueGeneratedNever();
        builder.Property(entity => entity.CaseId).HasColumnName("case_id").HasColumnType("uuid").IsRequired();
        builder.Property(entity => entity.FromStatus).HasColumnName("from_status").HasColumnType("varchar(30)").HasConversion<string>().HasMaxLength(30);
        builder.Property(entity => entity.ToStatus).HasColumnName("to_status").HasColumnType("varchar(30)").HasConversion<string>().IsRequired().HasMaxLength(30);
        builder.Property(entity => entity.Reason).HasColumnName("reason").HasColumnType("varchar(2000)").HasMaxLength(2000);
        builder.Property(entity => entity.ChangedByAccountId).HasColumnName("changed_by_account_id").HasColumnType("uuid");
        builder.Property(entity => entity.ChangedAt).HasColumnName("changed_at").HasColumnType("timestamptz").IsRequired();
        builder.HasOne<CompanyVerificationCase>().WithMany().HasForeignKey(entity => entity.CaseId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(entity => new { entity.CaseId, entity.ChangedAt });
    }
}
