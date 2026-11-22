using BizConnect.CommunityEvent.Domain.Content;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BizConnect.CommunityEvent.Infrastructure.Persistence.Configurations;

public sealed class ArticleReadConfiguration : IEntityTypeConfiguration<ArticleRead>
{
    public void Configure(EntityTypeBuilder<ArticleRead> b)
    {
        b.ToTable("article_reads");
        b.HasKey(x => new { x.ArticleId, x.AccountId });
        b.Property(x => x.ArticleId).HasColumnName("article_id");
        b.Property(x => x.AccountId).HasColumnName("account_id");
        b.Property(x => x.LastReadAt).HasColumnName("last_read_at");
        b.HasOne<Article>().WithMany().HasForeignKey(x => x.ArticleId).OnDelete(DeleteBehavior.Cascade);
    }
}
