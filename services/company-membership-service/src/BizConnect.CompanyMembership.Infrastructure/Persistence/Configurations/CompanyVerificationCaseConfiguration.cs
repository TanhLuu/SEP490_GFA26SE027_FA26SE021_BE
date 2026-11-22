using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.Protection;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BizConnect.CompanyMembership.Infrastructure.Persistence.Configurations;

public sealed class CompanyVerificationCaseConfiguration : IEntityTypeConfiguration<CompanyVerificationCase>
{
    /// <summary>At most one open case of each kind per company.</summary>
    public const string OpenCaseIndex = "UX_CompanyVerificationCase_open";
    private const string Statuses = "'AWAITING_OWNER', 'SUBMITTED', 'APPROVED', 'REJECTED', 'CANCELLED'";
    public void Configure(EntityTypeBuilder<CompanyVerificationCase> builder)
    {
        builder.ToTable("CompanyVerificationCase", table =>
        {
            table.HasCheckConstraint("CK_CompanyVerificationCase_kind", "\"kind\" IN ('CHANGE_REQUEST', 'REVERIFICATION')");
            table.HasCheckConstraint("CK_CompanyVerificationCase_status", $"\"status\" IN ({Statuses})");
            // Only a reverification has a severity and a due date.
            table.HasCheckConstraint("CK_CompanyVerificationCase_severity", "(\"kind\" = 'REVERIFICATION' AND \"severity\" IN ('NOTICE', 'SUSPEND') AND \"due_at\" IS NOT NULL) OR (\"kind\" = 'CHANGE_REQUEST' AND \"severity\" IS NULL)");
        });
        builder.HasKey(entity => entity.CaseId);
        builder.Property(entity => entity.CaseId).HasColumnName("case_id").HasColumnType("uuid").ValueGeneratedNever();
        builder.Property(entity => entity.CompanyId).HasColumnName("company_id").HasColumnType("uuid").IsRequired();
        builder.Property(entity => entity.Kind).HasColumnName("kind").HasColumnType("varchar(30)").HasConversion<string>().IsRequired().HasMaxLength(30);
        builder.Property(entity => entity.Status).HasColumnName("status").HasColumnType("varchar(30)").HasConversion<string>().IsRequired().HasMaxLength(30);
        builder.Property(entity => entity.Severity).HasColumnName("severity").HasColumnType("varchar(20)").HasConversion<string>().HasMaxLength(20);
        builder.Property(entity => entity.Reason).HasColumnName("reason").HasColumnType("varchar(2000)").IsRequired().HasMaxLength(2000);
        builder.Property(entity => entity.RequestedDocumentTypes).HasColumnName("requested_document_types").HasColumnType("text[]").IsRequired();
        builder.Property(entity => entity.DueAt).HasColumnName("due_at").HasColumnType("timestamptz");
        builder.Property(entity => entity.ProposedLegalName).HasColumnName("proposed_legal_name").HasColumnType("varchar(255)").HasMaxLength(255);
        // Proposed personal data is encrypted with the same purposes as the company's own columns.
        builder.Property(entity => entity.ProposedTaxId).HasColumnName("proposed_tax_id").HasColumnType("varchar(256)").HasMaxLength(256).IsPersonalData(CompanyPersonalData.TaxId);
        builder.Property(entity => entity.ProposedDisplayName).HasColumnName("proposed_display_name").HasColumnType("varchar(255)").HasMaxLength(255);
        builder.Property(entity => entity.ProposedEmail).HasColumnName("proposed_email").HasColumnType("varchar(1024)").HasMaxLength(1024).IsPersonalData(CompanyPersonalData.Email);
        builder.Property(entity => entity.ProposedPhone).HasColumnName("proposed_phone").HasColumnType("varchar(256)").HasMaxLength(256).IsPersonalData(CompanyPersonalData.Phone);
        builder.Property(entity => entity.ProposedAddress).HasColumnName("proposed_address").HasColumnType("varchar(500)").HasMaxLength(500);
        builder.Property(entity => entity.ProposedFoundedDate).HasColumnName("proposed_founded_date").HasColumnType("date");
        builder.Property(entity => entity.SuspendedByCase).HasColumnName("suspended_by_case").HasColumnType("boolean").IsRequired().HasDefaultValue(false);
        builder.Property(entity => entity.OpenedByAccountId).HasColumnName("opened_by_account_id").HasColumnType("uuid").IsRequired();
        builder.Property(entity => entity.SubmittedAt).HasColumnName("submitted_at").HasColumnType("timestamptz");
        builder.Property(entity => entity.DecidedByAccountId).HasColumnName("decided_by_account_id").HasColumnType("uuid");
        builder.Property(entity => entity.DecidedAt).HasColumnName("decided_at").HasColumnType("timestamptz");
        builder.Property(entity => entity.DecisionReason).HasColumnName("decision_reason").HasColumnType("varchar(2000)").HasMaxLength(2000);
        builder.Property(entity => entity.CreatedAt).HasColumnName("created_at").HasColumnType("timestamptz").IsRequired();
        builder.Property(entity => entity.UpdatedAt).HasColumnName("updated_at").HasColumnType("timestamptz").IsRequired();
        builder.Property(entity => entity.Version).HasColumnName("version").HasColumnType("bigint").IsRequired().HasDefaultValue(0L).IsConcurrencyToken();
        builder.HasOne<Company>().WithMany().HasForeignKey(entity => entity.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(entity => new { entity.CompanyId, entity.Kind }).IsUnique().HasDatabaseName(OpenCaseIndex).HasFilter("\"status\" IN ('AWAITING_OWNER', 'SUBMITTED')");
        builder.HasIndex(entity => new { entity.Status, entity.UpdatedAt });
    }
}
