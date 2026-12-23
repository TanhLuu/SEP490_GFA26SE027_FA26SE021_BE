using BizConnect.CompanyMembership.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BizConnect.CompanyMembership.Infrastructure.Persistence.Configurations;
public sealed class BusinessRegistrationHistoryConfiguration : IEntityTypeConfiguration<BusinessRegistrationHistory>
{
    public void Configure(EntityTypeBuilder<BusinessRegistrationHistory> builder)
    {
        builder.ToTable("BusinessRegistrationHistory", table =>
        {
            table.HasCheckConstraint("CK_BusinessRegistrationHistory_from_status", "\"from_status\" IN ('DRAFT', 'SUBMITTED', 'UNDER_REVIEW', 'NEED_MORE_INFO', 'APPROVED', 'CANCELLED')");
            table.HasCheckConstraint("CK_BusinessRegistrationHistory_to_status", "\"to_status\" IN ('DRAFT', 'SUBMITTED', 'UNDER_REVIEW', 'NEED_MORE_INFO', 'APPROVED', 'CANCELLED')");
        });
        builder.HasKey(entity => entity.HistoryId);
        builder.Property(entity => entity.HistoryId).HasColumnName("history_id").HasColumnType("uuid").IsRequired().ValueGeneratedNever();
        builder.Property(entity => entity.RegistrationId).HasColumnName("registration_id").HasColumnType("uuid").IsRequired();
        builder.Property(entity => entity.FromStatus).HasColumnName("from_status").HasColumnType("varchar(30)").HasConversion<string>().HasMaxLength(30);
        builder.Property(entity => entity.ToStatus).HasColumnName("to_status").HasColumnType("varchar(30)").HasConversion<string>().IsRequired().HasMaxLength(30);
        builder.Property(entity => entity.Reason).HasColumnName("reason").HasColumnType("text");
        builder.Property(entity => entity.ChangedByAccountId).HasColumnName("changed_by_account_id").HasColumnType("uuid");
        builder.Property(entity => entity.ChangedAt).HasColumnName("changed_at").HasColumnType("timestamptz").IsRequired();
        builder.HasOne<BusinessRegistration>().WithMany().HasForeignKey(entity => entity.RegistrationId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(entity => new { entity.RegistrationId, entity.ChangedAt });
    }
}
