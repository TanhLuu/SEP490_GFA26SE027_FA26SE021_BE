using BizConnect.CommunityEvent.Domain;
using BizConnect.CommunityEvent.Application.PublicLanding;
using Microsoft.EntityFrameworkCore;
using BizConnect.CommunityEvent.Application.Common;

namespace BizConnect.CommunityEvent.Infrastructure.Persistence;

public sealed class PublicLandingReader(CommunityEventDbContext db, TimeProvider clock) : IPublicLandingReader
{
    private static readonly EventStatus[] Upcoming = [EventStatus.PUBLISHED, EventStatus.OPEN, EventStatus.CLOSED];

    public async Task<PageResult<PublicArticle>> ArticlesAsync(Guid tenantId, int page, int pageSize, CancellationToken ct)
    {
        var query = db.Articles.AsNoTracking().Where(x => x.TenantId == tenantId
            && x.Visibility == ContentVisibility.PUBLIC && x.Status == ArticleStatus.PUBLISHED && x.PublishedAt != null);
        var count = await query.LongCountAsync(ct);
        var items = await query.OrderByDescending(x => x.PublishedAt).ThenBy(x => x.ArticleId)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Select(x => new PublicArticle(x.ArticleId, x.Title, x.Summary, x.PublishedAt!.Value, x.CoverObjectKey))
            .ToListAsync(ct);
        return new(items, count, page, pageSize);
    }

    public async Task<PublicLandingContent> ReadAsync(Guid tenantId, int events, int articles, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var eventRows = events == 0 ? [] : await db.Events.AsNoTracking()
            .Where(x => x.TenantId == tenantId && x.Visibility == ContentVisibility.PUBLIC && Upcoming.Contains(x.Status) && x.EndsAt > now)
            .OrderBy(x => x.StartsAt).ThenBy(x => x.EventId).Take(events)
            .Select(x => new PublicEvent(x.EventId, x.Title, x.Description, x.StartsAt, x.EndsAt, x.VenueName, x.AddressText,
                x.OnlineUrl != null, x.PaymentRequired, x.Status == EventStatus.OPEN))
            .ToListAsync(ct);
        var articleRows = articles == 0 ? [] : await db.Articles.AsNoTracking()
            .Where(x => x.TenantId == tenantId && x.Visibility == ContentVisibility.PUBLIC && x.Status == ArticleStatus.PUBLISHED && x.PublishedAt != null)
            .OrderByDescending(x => x.PublishedAt).ThenBy(x => x.ArticleId).Take(articles)
            .Select(x => new PublicArticle(x.ArticleId, x.Title, x.Summary, x.PublishedAt!.Value, x.CoverObjectKey))
            .ToListAsync(ct);
        return new(tenantId, eventRows, articleRows);
    }
}
