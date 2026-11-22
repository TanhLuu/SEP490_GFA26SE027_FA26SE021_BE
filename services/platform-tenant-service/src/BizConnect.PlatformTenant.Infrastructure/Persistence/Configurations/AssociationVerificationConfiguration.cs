using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using BizConnect.PlatformTenant.Domain.Entities;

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
            t.HasCheckConstraint("ck_association_verification_status", "status IN ('DRAFT', 'SUBMITTED', 'NEED_MORE_INFO', 'APPROVED', 'REJECTED', 'CANCELLED')");
            t.HasCheckConstraint("ck_association_verification_severity", "severity IS NULL OR severity IN ('NOTICE', 'SUSPEND')");
            // A reverification names what it asks for and when; an initial dossier never suspends anyone.
            t.HasCheckConstraint("ck_association_verification_request", "(kind = 'INITIAL' AND cardinality(requested_document_types) = 0 AND due_at IS NULL AND severity IS NULL AND NOT suspended_by_case) " + "OR (kind = 'REVERIFICATION' AND cardinality(requested_document_types) BETWEEN 1 AND 10 AND due_at IS NOT NULL AND severity IS NOT NULL)");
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
        b.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => x.TenantId).IsUnique().HasDatabaseName(OpenIndex).HasFilter(OpenFilter);
        b.HasIndex(x => new { x.Status, x.UpdatedAt });
        b.HasIndex(x => new { x.TenantId, x.Status, x.DecidedAt });
    }
}
