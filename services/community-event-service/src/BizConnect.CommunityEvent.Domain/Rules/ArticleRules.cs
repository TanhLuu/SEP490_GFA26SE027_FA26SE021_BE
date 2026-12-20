using BizConnect.CommunityEvent.Domain.ValueObjects;
using BizConnect.CommunityEvent.Domain.Exceptions;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Content;

namespace BizConnect.CommunityEvent.Domain.Rules;
public static class ArticleRules
{
    public const int MaximumFiles = 10;

    private static void EnsureFileLimit(int count)
    {
        if (count > MaximumFiles)
            throw new ArgumentException("An article can contain at most 10 images and files.");
    }

    public static Article Create(Guid tenantId, Guid authorAccountId, string title, string? summary, string body, ContentVisibility visibility, IReadOnlyCollection<MediaMetadata> media, DateTimeOffset now)
    {
        ContentRules.Id(tenantId);
        ContentRules.Id(authorAccountId);
        var article = new Article
        {
            ArticleId = Guid.NewGuid(),
            TenantId = tenantId,
            AuthorAccountId = authorAccountId,
            CreatedAt = now.ToUniversalTime()
        };
        ArticleRules.Update(article, title, summary, body, visibility, media, now);
        return article;
    }

    public static void EnsureVersion(Article entity, long expected)
    {
        if (expected < 1 || entity.Version != expected)
            throw new ContentStateException();
    }

    /// <summary>Edits keep the status: an archived article stays hidden while it is corrected, until it is restored.</summary>
    public static void Update(Article entity, string title, string? summary, string body, ContentVisibility visibility, IReadOnlyCollection<MediaMetadata> media, DateTimeOffset now)
    {
        if (entity.Status is not (ArticleStatus.DRAFT or ArticleStatus.PUBLISHED or ArticleStatus.ARCHIVED))
            throw new ContentStateException();
        ContentRules.Text(title, 300);
        ContentRules.Text(body, 1_000_000);
        ContentRules.OptionalText(summary, 10_000);
        ArgumentNullException.ThrowIfNull(media);
        if (visibility is not (ContentVisibility.PUBLIC or ContentVisibility.MEMBERS_ONLY) || media.Count > 50)
            throw new ArgumentException("Invalid visibility or child collection.");
        EnsureFileLimit(media.Count(x => x?.MediaType is ArticleMediaType.IMAGE or ArticleMediaType.FILE));
        var nextMedia = media.Select(x => ArticleMediaRules.Create(entity.ArticleId, x)).ToArray();
        if (now < entity.CreatedAt || now < entity.UpdatedAt)
            throw new ArgumentException("Invalid update timestamp.");
        entity.Title = title;
        entity.Summary = summary;
        entity.Body = body;
        entity.Visibility = visibility;
        entity.UpdatedAt = now.ToUniversalTime();
        entity._media.Clear();
        entity._media.AddRange(nextMedia);
    }

    public static void Presentation(Article entity, string format, string? cover)
    {
        if (format is not ("TEXT" or "MARKDOWN"))
            throw new ArgumentException("Unsupported article format.");
        if (cover is not null && !entity._media.Any(x => x.MediaType == ArticleMediaType.IMAGE && x.ObjectKey == cover))
            throw new ArgumentException("Cover must be an attached image.");
        entity.BodyFormat = format;
        entity.CoverObjectKey = cover;
    }

    public static void Restore(Article entity, DateTimeOffset now)
    {
        if (entity.Status != ArticleStatus.ARCHIVED || now < entity.UpdatedAt)
            throw new ContentStateException();
        EnsureFileLimit(entity.Media.Count(x => x.MediaType is ArticleMediaType.IMAGE or ArticleMediaType.FILE));
        entity.Status = ArticleStatus.PUBLISHED;
        entity.UpdatedAt = now.ToUniversalTime();
    }

    public static void Publish(Article entity, DateTimeOffset now)
    {
        if (entity.Status != ArticleStatus.DRAFT)
            throw new ContentStateException();
        if (now < entity.UpdatedAt)
            throw new ArgumentException("Invalid publication timestamp.");
        ContentRules.Text(entity.Title, 300);
        ContentRules.Text(entity.Body, 1_000_000);
        EnsureFileLimit(entity.Media.Count(x => x.MediaType is ArticleMediaType.IMAGE or ArticleMediaType.FILE));
        entity.Status = ArticleStatus.PUBLISHED;
        entity.PublishedAt = now.ToUniversalTime();
        entity.UpdatedAt = now.ToUniversalTime();
    }

    public static void Archive(Article entity, DateTimeOffset now)
    {
        if (entity.Status != ArticleStatus.PUBLISHED)
            throw new ContentStateException();
        if (now < entity.UpdatedAt)
            throw new ArgumentException("Invalid archive timestamp.");
        entity.Status = ArticleStatus.ARCHIVED;
        entity.UpdatedAt = now.ToUniversalTime();
    }
}
