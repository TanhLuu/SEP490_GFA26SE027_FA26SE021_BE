using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.Protection;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BizConnect.CompanyMembership.Infrastructure.Persistence.Configurations;

public sealed class CompanyVerificationDocumentConfiguration : IEntityTypeConfiguration<CompanyVerificationDocument>
{
    public void Configure(EntityTypeBuilder<CompanyVerificationDocument> builder)
    {
        builder.ToTable("CompanyVerificationDocument");
        builder.HasKey(entity => entity.DocumentId);
        builder.Property(entity => entity.DocumentId).HasColumnName("document_id").HasColumnType("uuid").ValueGeneratedNever();
        builder.Property(entity => entity.CaseId).HasColumnName("case_id").HasColumnType("uuid").IsRequired();
        builder.Property(entity => entity.DocumentType).HasColumnName("document_type").HasColumnType("varchar(80)").IsRequired().HasMaxLength(80);
        builder.Property(entity => entity.FileName).HasColumnName("file_name").HasColumnType("varchar(255)").IsRequired().HasMaxLength(255);
        builder.Property(entity => entity.ObjectKey).HasColumnName("object_key").HasColumnType("varchar(500)").IsRequired().HasMaxLength(500);
        builder.Property(entity => entity.ContentType).HasColumnName("content_type").HasColumnType("varchar(120)").IsRequired().HasMaxLength(120);
        builder.Property(entity => entity.ChecksumSha256).HasColumnName("checksum_sha256").HasColumnType("char(64)").IsRequired().HasMaxLength(64);
        builder.Property(entity => entity.UploadedAt).HasColumnName("uploaded_at").HasColumnType("timestamptz").IsRequired();
        builder.Property(entity => entity.RemovedAt).HasColumnName("removed_at").HasColumnType("timestamptz");
        builder.HasOne<CompanyVerificationCase>().WithMany().HasForeignKey(entity => entity.CaseId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(entity => new { entity.CaseId, entity.UploadedAt });
    }
}
