using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.Protection;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BizConnect.PlatformTenant.Infrastructure.Persistence.Configurations;

public sealed class TenantChangeRequestConfiguration : IEntityTypeConfiguration<TenantChangeRequest>
{
    /// <summary>At most one open change request per association.</summary>
    public const string OpenRequestIndex = "ux_tenant_change_requests_open";

    public void Configure(EntityTypeBuilder<TenantChangeRequest> b)
    {
        b.ToTable("tenant_change_requests", t => t.HasCheckConstraint("ck_tenant_change_request_status",
            "status IN ('AWAITING_TENANT', 'SUBMITTED', 'APPROVED', 'REJECTED', 'CANCELLED')"));
        b.HasKey(x => x.RequestId);
        b.Property(x => x.RequestId).HasColumnName("request_id").ValueGeneratedNever();
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(30).IsRequired();
        b.Property(x => x.Reason).HasColumnName("reason").HasMaxLength(2000).IsRequired();
        b.Property(x => x.ProposedLegalName).HasColumnName("proposed_legal_name").HasMaxLength(255);
        b.Property(x => x.ProposedDisplayName).HasColumnName("proposed_display_name").HasMaxLength(255);
        b.Property(x => x.ProposedShortName).HasColumnName("proposed_short_name").HasMaxLength(100);
        // Proposed contacts are encrypted with the same purposes as the profile's own columns.
        b.Property(x => x.ProposedContactEmail).HasColumnName("proposed_contact_email").HasMaxLength(1024)
            .IsPersonalData("platform.tenant.contact_email");
        b.Property(x => x.ProposedContactPhone).HasColumnName("proposed_contact_phone").HasMaxLength(256)
            .IsPersonalData("platform.tenant.contact_phone");
        b.Property(x => x.ProposedAddressText).HasColumnName("proposed_address_text").HasMaxLength(500);
        b.Property(x => x.RequestedByAccountId).HasColumnName("requested_by_account_id");
        b.Property(x => x.SubmittedAt).HasColumnName("submitted_at").HasColumnType("timestamp with time zone");
        b.Property(x => x.DecidedByAccountId).HasColumnName("decided_by_account_id");
        b.Property(x => x.DecidedAt).HasColumnName("decided_at").HasColumnType("timestamp with time zone");
        b.Property(x => x.DecisionReason).HasColumnName("decision_reason").HasMaxLength(2000);
        b.Property(x => x.CreatedAt).HasColumnName("created_at").HasColumnType("timestamp with time zone");
        b.Property(x => x.UpdatedAt).HasColumnName("updated_at").HasColumnType("timestamp with time zone");
        b.Property(x => x.Version).HasColumnName("version").IsConcurrencyToken();
        b.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => x.TenantId).IsUnique().HasDatabaseName(OpenRequestIndex)
            .HasFilter("status IN ('AWAITING_TENANT', 'SUBMITTED')");
        b.HasIndex(x => new { x.Status, x.UpdatedAt });
    }
}

public sealed class TenantChangeAttachmentConfiguration : IEntityTypeConfiguration<TenantChangeAttachment>
{
    public void Configure(EntityTypeBuilder<TenantChangeAttachment> b)
    {
        b.ToTable("tenant_change_attachments", t => t.HasCheckConstraint("ck_tenant_change_attachment_size",
            "size BETWEEN 12 AND 5242880 AND length(object_key) BETWEEN 1 AND 150 AND length(checksum_sha256) = 64 AND checksum_sha256 = lower(checksum_sha256)"));
        b.HasKey(x => x.AttachmentId);
        b.Property(x => x.AttachmentId).HasColumnName("attachment_id").ValueGeneratedNever();
        b.Property(x => x.RequestId).HasColumnName("request_id");
        b.Property(x => x.UploadedByAccountId).HasColumnName("uploaded_by_account_id");
        b.Property(x => x.DocumentTypeCode).HasColumnName("document_type_code").HasMaxLength(80);
        b.Property(x => x.DocumentTypeName).HasColumnName("document_type_name").HasMaxLength(200);
        b.Property(x => x.FileName).HasColumnName("file_name").HasMaxLength(200).IsRequired();
        b.Property(x => x.ContentType).HasColumnName("content_type").HasMaxLength(50).IsRequired();
        b.Property(x => x.ObjectKey).HasColumnName("object_key").HasMaxLength(150).IsRequired();
        b.Property(x => x.ChecksumSha256).HasColumnName("checksum_sha256").HasMaxLength(64).IsRequired();
        b.Property(x => x.Size).HasColumnName("size");
        b.Property(x => x.CreatedAt).HasColumnName("created_at").HasColumnType("timestamp with time zone");
        b.HasOne<TenantChangeRequest>().WithMany().HasForeignKey(x => x.RequestId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => new { x.RequestId, x.CreatedAt });
    }
}

public sealed class TenantProfileChangeConfiguration : IEntityTypeConfiguration<TenantProfileChange>
{
    public const string ValuePurpose = "platform.tenant.profile_change";

    public void Configure(EntityTypeBuilder<TenantProfileChange> b)
    {
        b.ToTable("tenant_profile_changes", t => t.HasCheckConstraint("ck_tenant_profile_change_source",
            "source IN ('TENANT_EDIT', 'REQUEST_APPROVED')"));
        b.HasKey(x => x.ChangeId);
        b.Property(x => x.ChangeId).HasColumnName("change_id").ValueGeneratedNever();
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.Field).HasColumnName("field").HasMaxLength(40).IsRequired();
        b.Property(x => x.OldValue).HasColumnName("old_value").IsPersonalData(ValuePurpose);
        b.Property(x => x.NewValue).HasColumnName("new_value").IsPersonalData(ValuePurpose);
        b.Property(x => x.Source).HasColumnName("source").HasConversion<string>().HasMaxLength(20).IsRequired();
        b.Property(x => x.RequestId).HasColumnName("request_id");
        b.Property(x => x.ChangedByAccountId).HasColumnName("changed_by_account_id");
        b.Property(x => x.ChangedAt).HasColumnName("changed_at").HasColumnType("timestamp with time zone");
        b.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => new { x.TenantId, x.ChangedAt });
    }
}
