using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using BizConnect.PlatformTenant.Domain.Entities;

namespace BizConnect.PlatformTenant.Infrastructure.Persistence.Configurations;

public sealed class AssociationVerificationDocumentConfiguration : IEntityTypeConfiguration<AssociationVerificationDocument>
{
    public void Configure(EntityTypeBuilder<AssociationVerificationDocument> b)
    {
        b.ToTable("association_verification_documents", t =>
        {
            t.HasCheckConstraint("ck_association_verification_document_file", "size BETWEEN 12 AND 5242880 AND length(object_key) BETWEEN 1 AND 150 AND length(checksum_sha256) = 64 AND checksum_sha256 = lower(checksum_sha256)");
            t.HasCheckConstraint("ck_association_verification_document_type", "content_type IN ('application/pdf', 'image/png', 'image/jpeg') AND length(trim(document_type_code)) > 0 AND length(trim(document_type_name)) > 0");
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
        b.Property(x => x.RemovedAt).HasColumnName("removed_at").HasColumnType("timestamp with time zone");
        b.HasOne<AssociationVerification>().WithMany().HasForeignKey(x => x.VerificationId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => new { x.VerificationId, x.UploadedAt });
    }
}
