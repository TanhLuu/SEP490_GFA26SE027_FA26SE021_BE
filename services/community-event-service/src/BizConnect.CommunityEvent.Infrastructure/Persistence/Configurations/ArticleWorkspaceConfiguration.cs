using BizConnect.CommunityEvent.Domain.Content;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BizConnect.CommunityEvent.Infrastructure.Persistence.Configurations;

public sealed class ArticleFileConfiguration : IEntityTypeConfiguration<ArticleFile>
{
    public void Configure(EntityTypeBuilder<ArticleFile> b)
    {
        b.ToTable("article_files",t => t.HasCheckConstraint("ck_article_file_size","octet_length(content) BETWEEN 4 AND 10485760"));
        b.HasKey(x=>x.FileId); b.Property(x=>x.FileId).HasColumnName("file_id").ValueGeneratedNever();
        b.Property(x=>x.TenantId).HasColumnName("tenant_id"); b.Property(x=>x.UploadedByAccountId).HasColumnName("uploaded_by_account_id");
        b.Property(x=>x.FileName).HasColumnName("file_name").HasMaxLength(200);
        b.Property(x=>x.ContentType).HasColumnName("content_type").HasMaxLength(150);
        b.Property(x=>x.Content).HasColumnName("content"); b.Property(x=>x.CreatedAt).HasColumnName("created_at");
        b.Property(x=>x.Retained).HasColumnName("retained");
        b.HasIndex(x=>new{x.TenantId,x.UploadedByAccountId});
    }
}
public sealed class ArticleRevisionConfiguration : IEntityTypeConfiguration<ArticleRevision>
{
    public void Configure(EntityTypeBuilder<ArticleRevision> b)
    {
        b.ToTable("article_revisions"); b.HasKey(x=>x.RevisionId);
        b.Property(x=>x.RevisionId).HasColumnName("revision_id").ValueGeneratedNever();
        b.Property(x=>x.ArticleId).HasColumnName("article_id"); b.Property(x=>x.Version).HasColumnName("version");
        b.Property(x=>x.EditedByAccountId).HasColumnName("edited_by_account_id");
        b.Property(x=>x.Snapshot).HasColumnName("snapshot").HasColumnType("jsonb"); b.Property(x=>x.SavedAt).HasColumnName("saved_at");
        b.HasIndex(x=>new{x.ArticleId,x.Version}).IsUnique();
        b.HasOne<Article>().WithMany().HasForeignKey(x=>x.ArticleId).OnDelete(DeleteBehavior.Cascade);
    }
}
public sealed class ArticleReadConfiguration : IEntityTypeConfiguration<ArticleRead>
{
    public void Configure(EntityTypeBuilder<ArticleRead> b)
    {
        b.ToTable("article_reads"); b.HasKey(x=>new{x.ArticleId,x.AccountId});
        b.Property(x=>x.ArticleId).HasColumnName("article_id"); b.Property(x=>x.AccountId).HasColumnName("account_id");
        b.Property(x=>x.FirstReadAt).HasColumnName("first_read_at");
        b.Property(x=>x.LastReadAt).HasColumnName("last_read_at");
        b.HasOne<Article>().WithMany().HasForeignKey(x=>x.ArticleId).OnDelete(DeleteBehavior.Cascade);
    }
}
