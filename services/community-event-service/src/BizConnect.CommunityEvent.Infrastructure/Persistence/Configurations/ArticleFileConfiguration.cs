using BizConnect.CommunityEvent.Domain.Content;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BizConnect.CommunityEvent.Infrastructure.Persistence.Configurations;

public sealed class ArticleFileConfiguration : IEntityTypeConfiguration<ArticleFile>
{
    public void Configure(EntityTypeBuilder<ArticleFile> b)
    {
        b.ToTable("article_files", t => t.HasCheckConstraint("ck_article_file_size", "size BETWEEN 4 AND 10485760 AND length(object_key) BETWEEN 1 AND 150 AND length(checksum_sha256) = 64 AND checksum_sha256 = lower(checksum_sha256)"));
        b.HasKey(x => x.FileId);
        b.Property(x => x.FileId).HasColumnName("file_id").ValueGeneratedNever();
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.UploadedByAccountId).HasColumnName("uploaded_by_account_id");
        b.Property(x => x.FileName).HasColumnName("file_name").HasMaxLength(200);
        b.Property(x => x.ContentType).HasColumnName("content_type").HasMaxLength(150);
        b.Property(x => x.ObjectKey).HasColumnName("object_key").HasMaxLength(150).IsRequired();
        b.Property(x => x.ChecksumSha256).HasColumnName("checksum_sha256").HasMaxLength(64).IsRequired();
        b.Property(x => x.Size).HasColumnName("size");
        b.Property(x => x.CreatedAt).HasColumnName("created_at");
        b.Property(x => x.Retained).HasColumnName("retained");
        b.HasIndex(x => new { x.TenantId, x.UploadedByAccountId });
    }
}
