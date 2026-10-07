using BizConnect.CommunityEvent.Domain.Content;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BizConnect.CommunityEvent.Infrastructure.Persistence.Configurations;

public sealed class ArticleConfiguration : IEntityTypeConfiguration<Article>
{
    public void Configure(EntityTypeBuilder<Article> builder)
    {
        builder.ToTable("articles", table =>
        {
            table.HasCheckConstraint("ck_articles_status", "status IN ('DRAFT', 'PUBLISHED', 'ARCHIVED')");
            table.HasCheckConstraint("ck_articles_visibility", "visibility IN ('PUBLIC', 'MEMBERS_ONLY', 'TARGETED')");
        });
        builder.HasKey(x => x.ArticleId);
        builder.Property(x => x.ArticleId).ValueGeneratedNever();
        builder.Property(x => x.ArticleId).HasColumnName("article_id").HasColumnType("uuid");
        builder.Property(x => x.TenantId).HasColumnName("tenant_id").HasColumnType("uuid");
        builder.Property(x => x.CategoryId).HasColumnName("category_id").HasColumnType("uuid");
        builder.Property(x => x.Title).HasColumnName("title").HasMaxLength(300).IsRequired();
        builder.Property(x => x.Summary).HasColumnName("summary").HasColumnType("text");
        builder.Property(x => x.Body).HasColumnName("body").HasColumnType("text").IsRequired();
        builder.Property(x => x.Status).HasColumnName("status").HasMaxLength(20).IsRequired();
        builder.Property(x => x.Visibility).HasColumnName("visibility").HasMaxLength(20).IsRequired();
        builder.Property(x => x.AuthorAccountId).HasColumnName("author_account_id").HasColumnType("uuid");
        builder.Property(x => x.PublishedAt).HasColumnName("published_at").HasColumnType("timestamp with time zone");
        builder.Property(x => x.CreatedAt).HasColumnName("created_at").HasColumnType("timestamp with time zone");
        builder.Property(x => x.UpdatedAt).HasColumnName("updated_at").HasColumnType("timestamp with time zone");
        builder.Property(x => x.Version).HasColumnName("version").HasColumnType("bigint");
        builder.Property(x => x.Version).IsConcurrencyToken();
        builder.HasOne(x => x.Category).WithMany().HasForeignKey(x => x.CategoryId).OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(x => x.Audiences).WithOne().HasForeignKey(x => x.ArticleId).OnDelete(DeleteBehavior.Cascade);
        builder.HasMany(x => x.Media).WithOne().HasForeignKey(x => x.ArticleId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(x => x.Audiences).HasField("_audiences").UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.Navigation(x => x.Media).HasField("_media").UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.HasIndex(x => new { x.TenantId, x.Status, x.CreatedAt }).HasDatabaseName("ix_articles_tenant_status_created_at");
        builder.HasIndex(x => new { x.TenantId, x.Visibility, x.PublishedAt }).HasDatabaseName("ix_articles_tenant_visibility_published_at");
    }
}
