using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Rules;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Content;
using BizConnect.CommunityEvent.Domain.Content;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.CommunityEvent.Infrastructure.Persistence.Stores;
public sealed class ContentStore(CommunityEventDbContext db) : IContentStore
{
    public void Delete(Article article) => db.Articles.Remove(article);
    public void Add(Article article) => db.Articles.Add(article);
    public void ExpectVersion(Article article, long version)
    {
        var property = db.Entry(article).Property(x => x.Version);
        property.OriginalValue = version;
        // Child-only/no-op edits still contend on the aggregate version.
        property.IsModified = true;
    }

    public Task<Article?> FindArticleAsync(Guid tenantId, Guid articleId, CancellationToken ct) => db.Articles.AsSplitQuery().Include(x => x.Media).SingleOrDefaultAsync(x => x.TenantId == tenantId && x.ArticleId == articleId, ct);
    private IQueryable<Article> Filter(Guid tenantId, ContentQuery filter)
    {
        var query = db.Articles.AsNoTracking().Where(x => x.TenantId == tenantId);
        if (!string.IsNullOrWhiteSpace(filter.Search))
            query = query.Where(x => x.Title.ToLower().Contains(filter.Search.Trim().ToLower()));
        if (filter.Status is not null)
        {
            var parsed = EnumText.Parse<ArticleStatus>(filter.Status);
            query = query.Where(x => x.Status == parsed);
        }

        if (filter.Visibility is not null)
        {
            var parsed = EnumText.Parse<ContentVisibility>(filter.Visibility);
            query = query.Where(x => x.Visibility == parsed);
        }

        if (filter.PublishedFrom is not null)
            query = query.Where(x => x.PublishedAt >= filter.PublishedFrom);
        if (filter.PublishedTo is not null)
            query = query.Where(x => x.PublishedAt <= filter.PublishedTo);
        return query;
    }

    public Task<bool> NeedsReaderVerificationAsync(Guid tenantId, ContentQuery filter, CancellationToken ct) => Filter(tenantId, filter).AnyAsync(x => x.Status == ArticleStatus.PUBLISHED && x.Visibility == ContentVisibility.MEMBERS_ONLY, ct);
    public async Task<PageResult<ArticleSummary>> ArticlesAsync(Guid tenantId, ContentQuery filter, PageRequest page, ContentReaderContext? reader, CancellationToken ct)
    {
        var query = Filter(tenantId, filter);
        if (reader is not null)
        {
            query = query.Where(x => x.Status == ArticleStatus.PUBLISHED && x.TenantId == reader.TenantId && (x.Visibility == ContentVisibility.PUBLIC || (x.Visibility == ContentVisibility.MEMBERS_ONLY && reader.ActiveMembership)));
        }

        // Eligibility is part of the SQL predicate before COUNT/OFFSET/LIMIT, never post-page filtering.
        var count = await query.LongCountAsync(ct);
        var items = await query.OrderByDescending(x => x.CreatedAt).ThenBy(x => x.ArticleId).Skip(page.Offset).Take(page.PageSize).Select(x => new ArticleSummary(x.ArticleId, x.TenantId, x.Title, x.Summary, x.Status, x.Visibility, x.PublishedAt, x.CreatedAt, x.Version, x.CoverObjectKey)).ToListAsync(ct);
        return new(items, count, page.Page, page.PageSize);
    }
}
