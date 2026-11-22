using BizConnect.CommunityEvent.Domain.Content;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BizConnect.CommunityEvent.Infrastructure.Persistence.Configurations;

public sealed class ArticleRevisionConfiguration : IEntityTypeConfiguration<ArticleRevision>
{
    public void Configure(EntityTypeBuilder<ArticleRevision> b)
    {
        b.ToTable("article_revisions");
        b.HasKey(x => x.RevisionId);
        b.Property(x => x.RevisionId).HasColumnName("revision_id").ValueGeneratedNever();
        b.Property(x => x.ArticleId).HasColumnName("article_id");
        b.Property(x => x.Version).HasColumnName("version");
        b.Property(x => x.EditedByAccountId).HasColumnName("edited_by_account_id");
        b.Property(x => x.Snapshot).HasColumnName("snapshot").HasColumnType("jsonb");
        b.Property(x => x.SavedAt).HasColumnName("saved_at");
        b.HasIndex(x => new { x.ArticleId, x.Version }).IsUnique();
        b.HasOne<Article>().WithMany().HasForeignKey(x => x.ArticleId).OnDelete(DeleteBehavior.Cascade);
    }
}
