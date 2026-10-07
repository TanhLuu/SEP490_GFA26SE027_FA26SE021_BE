using BizConnect.CommunityEvent.Domain.Content;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BizConnect.CommunityEvent.Infrastructure.Persistence.Configurations;

public sealed class ArticleAudienceConfiguration : IEntityTypeConfiguration<ArticleAudience>
{
    public void Configure(EntityTypeBuilder<ArticleAudience> builder)
    {
        builder.ToTable("article_audiences", table =>
        {
            table.HasCheckConstraint("ck_article_audiences_type", "audience_type IN ('MEMBERSHIP_TIER', 'ORGANIZATION_UNIT', 'COMPANY', 'ACCOUNT')");
        });
        builder.HasKey(x => x.ArticleAudienceId);
        builder.Property(x => x.ArticleAudienceId).ValueGeneratedNever();
        builder.Property(x => x.ArticleAudienceId).HasColumnName("article_audience_id").HasColumnType("uuid");
        builder.Property(x => x.ArticleId).HasColumnName("article_id").HasColumnType("uuid");
        builder.Property(x => x.AudienceType).HasColumnName("audience_type").HasMaxLength(30).IsRequired();
        builder.Property(x => x.AudienceId).HasColumnName("audience_id").HasColumnType("uuid");
        builder.HasIndex(x => new { x.ArticleId, x.AudienceType, x.AudienceId }).IsUnique().HasDatabaseName("ux_article_audiences_article_type_target");
    }
}
