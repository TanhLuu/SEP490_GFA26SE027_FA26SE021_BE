using BizConnect.PlatformTenant.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BizConnect.PlatformTenant.Infrastructure.Persistence.Configurations;

public sealed class AssociationVerificationConfiguration : IEntityTypeConfiguration<AssociationVerification>
{
    /// <summary>At most one open legal dossier per association.</summary>
    public const string OpenIndex = "ux_association_verifications_open";
    private const string OpenFilter = "status IN ('DRAFT', 'SUBMITTED', 'NEED_MORE_INFO')";

    public void Configure(EntityTypeBuilder<AssociationVerification> b)
    {
        b.ToTable("association_verifications", t =>
        {
            t.HasCheckConstraint("ck_association_verification_kind", "kind IN ('INITIAL', 'REVERIFICATION')");
            t.HasCheckConstraint("ck_association_verification_status",
                "status IN ('DRAFT', 'SUBMITTED', 'NEED_MORE_INFO', 'APPROVED', 'REJECTED', 'CANCELLED')");
            t.HasCheckConstraint("ck_association_verification_severity", "severity IS NULL OR severity IN ('NOTICE', 'SUSPEND')");
            // A reverification names what it asks for and when; an initial dossier never suspends anyone.
            t.HasCheckConstraint("ck_association_verification_request",
                "(kind = 'INITIAL' AND cardinality(requested_document_types) = 0 AND due_at IS NULL AND severity IS NULL AND NOT suspended_by_case) " +
                "OR (kind = 'REVERIFICATION' AND cardinality(requested_document_types) BETWEEN 1 AND 10 AND due_at IS NOT NULL AND severity IS NOT NULL)");
        });
        b.HasKey(x => x.VerificationId);
        b.Property(x => x.VerificationId).HasColumnName("verification_id").ValueGeneratedNever();
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.Kind).HasColumnName("kind").HasConversion<string>().HasMaxLength(20).IsRequired();
        b.Property(x => x.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(20).IsRequired();
        b.Property(x => x.RequestedDocumentTypes).HasColumnName("requested_document_types").HasColumnType("text[]").IsRequired();
        b.Property(x => x.Reason).HasColumnName("reason").HasMaxLength(1000);
        b.Property(x => x.DueAt).HasColumnName("due_at").HasColumnType("timestamp with time zone");
        b.Property(x => x.Severity).HasColumnName("severity").HasConversion<string>().HasMaxLength(10);
        b.Property(x => x.SuspendedByCase).HasColumnName("suspended_by_case");
        b.Property(x => x.DecisionReason).HasColumnName("decision_reason").HasMaxLength(1000);
        b.Property(x => x.SubmittedAt).HasColumnName("submitted_at").HasColumnType("timestamp with time zone");
        b.Property(x => x.DecidedAt).HasColumnName("decided_at").HasColumnType("timestamp with time zone");
        b.Property(x => x.DecidedByAccountId).HasColumnName("decided_by_account_id");
        b.Property(x => x.CreatedAt).HasColumnName("created_at").HasColumnType("timestamp with time zone");
        b.Property(x => x.UpdatedAt).HasColumnName("updated_at").HasColumnType("timestamp with time zone");
        b.Property(x => x.Version).HasColumnName("version").IsConcurrencyToken();
        b.Ignore(x => x.IsOpen);
        b.Ignore(x => x.IsEditable);
        b.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => x.TenantId).IsUnique().HasDatabaseName(OpenIndex).HasFilter(OpenFilter);
        b.HasIndex(x => new { x.Status, x.UpdatedAt });
        b.HasIndex(x => new { x.TenantId, x.Status, x.DecidedAt });
    }
}

public sealed class AssociationVerificationDocumentConfiguration : IEntityTypeConfiguration<AssociationVerificationDocument>
{
    public void Configure(EntityTypeBuilder<AssociationVerificationDocument> b)
    {
        b.ToTable("association_verification_documents", t =>
        {
            t.HasCheckConstraint("ck_association_verification_document_file",
                "size BETWEEN 12 AND 5242880 AND length(object_key) BETWEEN 1 AND 150 AND length(checksum_sha256) = 64 AND checksum_sha256 = lower(checksum_sha256)");
            t.HasCheckConstraint("ck_association_verification_document_type",
                "content_type IN ('application/pdf', 'image/png', 'image/jpeg') AND length(trim(document_type_code)) > 0 AND length(trim(document_type_name)) > 0");
        });
        b.HasKey(x => x.DocumentId);
        b.Property(x => x.DocumentId).HasColumnName("document_id").ValueGeneratedNever();
        b.Property(x => x.VerificationId).HasColumnName("verification_id");
        b.Property(x => x.DocumentTypeCode).HasColumnName("document_type_code").HasMaxLength(80).IsRequired();
        b.Property(x => x.DocumentTypeName).HasColumnName("document_type_name").HasMaxLength(200).IsRequired();
        b.Property(x => x.Required).HasColumnName("required");
        b.Property(x => x.FileName).HasColumnName("file_name").HasMaxLength(200).IsRequired();
        b.Property(x => x.ContentType).HasColumnName("content_type").HasMaxLength(50).IsRequired();
        b.Property(x => x.ObjectKey).HasColumnName("object_key").HasMaxLength(150).IsRequired();
        b.Property(x => x.ChecksumSha256).HasColumnName("checksum_sha256").HasMaxLength(64).IsRequired();
        b.Property(x => x.Size).HasColumnName("size");
        b.Property(x => x.UploadedByAccountId).HasColumnName("uploaded_by_account_id");
        b.Property(x => x.UploadedAt).HasColumnName("uploaded_at").HasColumnType("timestamp with time zone");
        b.HasOne<AssociationVerification>().WithMany().HasForeignKey(x => x.VerificationId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => new { x.VerificationId, x.UploadedAt });
    }
}

public sealed class AssociationVerificationHistoryConfiguration : IEntityTypeConfiguration<AssociationVerificationHistory>
{
    public void Configure(EntityTypeBuilder<AssociationVerificationHistory> b)
    {
        b.ToTable("association_verification_history", t => t.HasCheckConstraint("ck_association_verification_history_status",
            "to_status IN ('DRAFT', 'SUBMITTED', 'NEED_MORE_INFO', 'APPROVED', 'REJECTED', 'CANCELLED')"));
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
