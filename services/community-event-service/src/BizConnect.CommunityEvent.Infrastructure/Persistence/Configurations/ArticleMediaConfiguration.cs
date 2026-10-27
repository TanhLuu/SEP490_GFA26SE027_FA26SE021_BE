using BizConnect.CommunityEvent.Domain.Content;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BizConnect.CommunityEvent.Infrastructure.Persistence.Configurations;

public sealed class ArticleMediaConfiguration : IEntityTypeConfiguration<ArticleMedia>
{
    public void Configure(EntityTypeBuilder<ArticleMedia> builder)
    {
        builder.ToTable("article_media", table =>
        {
            table.HasCheckConstraint("ck_article_media_type", "media_type IN ('IMAGE', 'FILE', 'VIDEO_LINK')");
        });
        builder.HasKey(x => x.ArticleMediaId);
        builder.Property(x => x.ArticleMediaId).ValueGeneratedNever();
        builder.Property(x => x.ArticleMediaId).HasColumnName("article_media_id").HasColumnType("uuid");
        builder.Property(x => x.ArticleId).HasColumnName("article_id").HasColumnType("uuid");
        builder.Property(x => x.MediaType).HasConversion<string>().HasColumnName("media_type").HasMaxLength(20).IsRequired();
        builder.Property(x => x.FileName).HasColumnName("file_name").HasMaxLength(255);
        builder.Property(x => x.ObjectKey).HasColumnName("object_key").HasMaxLength(500);
        builder.Property(x => x.ExternalUrl).HasColumnName("external_url").HasMaxLength(1000);
        builder.Property(x => x.SortOrder).HasColumnName("sort_order").HasColumnType("integer");
        builder.Property(x => x.SortOrder).HasDefaultValue(0);
    }
}
