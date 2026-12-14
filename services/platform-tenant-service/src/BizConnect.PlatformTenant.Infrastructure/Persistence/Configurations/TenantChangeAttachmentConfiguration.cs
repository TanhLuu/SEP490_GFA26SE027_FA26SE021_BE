
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using BizConnect.PlatformTenant.Domain.Entities;

namespace BizConnect.PlatformTenant.Infrastructure.Persistence.Configurations;

public sealed class TenantChangeAttachmentConfiguration : IEntityTypeConfiguration<TenantChangeAttachment>
{
    public void Configure(EntityTypeBuilder<TenantChangeAttachment> b)
    {
        b.ToTable("tenant_change_attachments", t => t.HasCheckConstraint("ck_tenant_change_attachment_size", "size BETWEEN 12 AND 5242880 AND length(object_key) BETWEEN 1 AND 150 AND length(checksum_sha256) = 64 AND checksum_sha256 = lower(checksum_sha256)"));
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
        b.Property(x => x.RemovedAt).HasColumnName("removed_at").HasColumnType("timestamp with time zone");
        b.HasOne<TenantChangeRequest>().WithMany().HasForeignKey(x => x.RequestId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => new { x.RequestId, x.CreatedAt });
    }
}
