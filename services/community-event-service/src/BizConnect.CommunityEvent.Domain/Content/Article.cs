namespace BizConnect.CommunityEvent.Domain.Content;

public sealed class Article
{
    private readonly List<ArticleMedia> _media = [];
    private Article() { }
    public Guid ArticleId { get; private set; }
    public Guid TenantId { get; private set; }
    public Guid? CategoryId { get; private set; }
    public string Title { get; private set; } = null!;
    public string? Summary { get; private set; }
    public string Body { get; private set; } = null!;
    public string BodyFormat { get; private set; } = "TEXT";
    public string? CoverObjectKey { get; private set; }
    public string Status { get; private set; } = "DRAFT";
    public string Visibility { get; private set; } = null!;
    public Guid AuthorAccountId { get; private set; }
    public DateTimeOffset? PublishedAt { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }
    public long Version { get; private set; }
    public ContentCategory? Category { get; private set; }
    public IReadOnlyCollection<ArticleMedia> Media => _media.AsReadOnly();

    public static Article Create(Guid tenantId, Guid authorAccountId, ContentCategory? category,
        string title, string? summary, string body, string visibility,
        IReadOnlyCollection<MediaMetadata> media, DateTimeOffset now)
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
        article.Update(category, title, summary, body, visibility, media, now);
        return article;
    }

    public void EnsureVersion(long expected)
    {
        if (expected < 1 || Version != expected) throw new ContentStateException();
    }

    public void Update(ContentCategory? category, string title, string? summary, string body, string visibility,
        IReadOnlyCollection<MediaMetadata> media, DateTimeOffset now)
    {
        if (Status is not ("DRAFT" or "PUBLISHED")) throw new ContentStateException();
        ContentRules.Text(title, 300);
        ContentRules.Text(body, 1_000_000);
        ContentRules.OptionalText(summary, 10_000);
        ArgumentNullException.ThrowIfNull(media);
        if (visibility is not ("PUBLIC" or "MEMBERS_ONLY") || media.Count > 50)
            throw new ArgumentException("Invalid visibility or child collection.");
        var nextMedia = media.Select(x => ArticleMedia.Create(ArticleId, x)).ToArray();
        if (category?.CategoryId != CategoryId) category?.EnsureAssignable(TenantId);
        if (category is not null && category.TenantId != TenantId) throw new ArgumentException("Invalid category.");
        if (now < CreatedAt || now < UpdatedAt) throw new ArgumentException("Invalid update timestamp.");
        CategoryId = category?.CategoryId;
        Category = category;
        Title = title;
        Summary = summary;
        Body = body;
        Visibility = visibility;
        UpdatedAt = now.ToUniversalTime();
        _media.Clear();
        _media.AddRange(nextMedia);
    }

    public void Presentation(string format, string? cover)
    {
        if (format is not ("TEXT" or "MARKDOWN")) throw new ArgumentException("Unsupported article format.");
        if (cover is not null && !_media.Any(x => x.MediaType == "IMAGE" && x.ObjectKey == cover))
            throw new ArgumentException("Cover must be an attached image.");
        BodyFormat = format; CoverObjectKey = cover;
    }

    public void Restore(DateTimeOffset now)
    {
        if (Status != "ARCHIVED" || now < UpdatedAt) throw new ContentStateException();
        Status = "PUBLISHED"; UpdatedAt = now.ToUniversalTime();
    }

    public void Publish(DateTimeOffset now)
    {
        if (Status != "DRAFT") throw new ContentStateException();
        if (now < UpdatedAt) throw new ArgumentException("Invalid publication timestamp.");
        ContentRules.Text(Title, 300);
        ContentRules.Text(Body, 1_000_000);
        Status = "PUBLISHED";
        PublishedAt = now.ToUniversalTime();
        UpdatedAt = now.ToUniversalTime();
    }

    public void Archive(DateTimeOffset now)
    {
        if (Status != "PUBLISHED") throw new ContentStateException();
        if (now < UpdatedAt) throw new ArgumentException("Invalid archive timestamp.");
        Status = "ARCHIVED";
        UpdatedAt = now.ToUniversalTime();
    }
}
