using BizConnect.CommunityEvent.Application.PublicLanding;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.CommunityEvent.Infrastructure.Persistence;

public sealed class PublicLandingReader(CommunityEventDbContext db, TimeProvider clock) : IPublicLandingReader
{
    private static readonly string[] Upcoming = ["PUBLISHED", "OPEN", "CLOSED"];

    public async Task<PublicLandingContent> ReadAsync(Guid tenantId, int events, int articles, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var eventRows = events == 0 ? [] : await db.Events.AsNoTracking()
            .Where(x => x.TenantId == tenantId && x.Visibility == "PUBLIC" && Upcoming.Contains(x.Status) && x.EndsAt > now)
            .OrderBy(x => x.StartsAt).ThenBy(x => x.EventId).Take(events)
            .Select(x => new PublicEvent(x.EventId, x.Title, x.Description, x.StartsAt, x.EndsAt, x.VenueName, x.AddressText,
                x.OnlineUrl != null, x.PaymentRequired, x.Status == "OPEN"))
            .ToListAsync(ct);
        var articleRows = articles == 0 ? [] : await db.Articles.AsNoTracking()
            .Where(x => x.TenantId == tenantId && x.Visibility == "PUBLIC" && x.Status == "PUBLISHED" && x.PublishedAt != null)
            .OrderByDescending(x => x.PublishedAt).ThenBy(x => x.ArticleId).Take(articles)
            .Select(x => new PublicArticle(x.ArticleId, x.Title, x.Summary, x.PublishedAt!.Value, x.CoverObjectKey))
            .ToListAsync(ct);
        return new(tenantId, eventRows, articleRows);
    }
}
