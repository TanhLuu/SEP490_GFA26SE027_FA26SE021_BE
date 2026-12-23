using BizConnect.CompanyMembership.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BizConnect.CompanyMembership.Infrastructure.Persistence.Configurations;
public sealed class BusinessRegistrationConfiguration : IEntityTypeConfiguration<BusinessRegistration>
{
    public const string ApplicantAccountIndex = "UX_BusinessRegistration_ApplicantAccount";
    public void Configure(EntityTypeBuilder<BusinessRegistration> builder)
    {
        builder.ToTable("BusinessRegistration", table =>
        {
            table.HasCheckConstraint("CK_BusinessRegistration_status", "\"status\" IN ('DRAFT', 'SUBMITTED', 'UNDER_REVIEW', 'NEED_MORE_INFO', 'APPROVED', 'CANCELLED')");
        });
        builder.HasKey(entity => entity.RegistrationId);
        // One open registration per account; cancelled ones stay as history.
        builder.HasIndex(entity => entity.ApplicantAccountId).HasDatabaseName(ApplicantAccountIndex).IsUnique().HasFilter("status <> 'CANCELLED'");
        builder.Property(entity => entity.RegistrationId).HasColumnName("registration_id").HasColumnType("uuid").IsRequired().ValueGeneratedNever();
        builder.Property(entity => entity.ApplicantAccountId).HasColumnName("applicant_account_id").HasColumnType("uuid").IsRequired();
        builder.Property(entity => entity.CompanyId).HasColumnName("company_id").HasColumnType("uuid").IsRequired();
        builder.Property(entity => entity.Status).HasColumnName("status").HasColumnType("varchar(30)").HasConversion<string>().IsRequired().HasMaxLength(30);
        builder.Property(entity => entity.SubmittedAt).HasColumnName("submitted_at").HasColumnType("timestamptz");
        builder.Property(entity => entity.ReviewedByAccountId).HasColumnName("reviewed_by_account_id").HasColumnType("uuid");
        builder.Property(entity => entity.ReviewedAt).HasColumnName("reviewed_at").HasColumnType("timestamptz");
        builder.Property(entity => entity.DecisionReason).HasColumnName("decision_reason").HasColumnType("text");
        builder.Property(entity => entity.CreatedAt).HasColumnName("created_at").HasColumnType("timestamptz").IsRequired();
        builder.Property(entity => entity.UpdatedAt).HasColumnName("updated_at").HasColumnType("timestamptz").IsRequired();
        builder.Property(entity => entity.Version).HasColumnName("version").HasColumnType("bigint").IsRequired().HasDefaultValue(0L).IsConcurrencyToken();
        builder.HasOne<Company>().WithMany().HasForeignKey(entity => entity.CompanyId).OnDelete(DeleteBehavior.Restrict);
    }
}
