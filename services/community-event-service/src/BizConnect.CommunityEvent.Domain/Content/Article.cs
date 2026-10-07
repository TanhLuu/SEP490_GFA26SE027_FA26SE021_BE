namespace BizConnect.CommunityEvent.Domain.Content;

public sealed class Article
{
    private readonly List<ArticleAudience> _audiences = [];
    private readonly List<ArticleMedia> _media = [];
    private Article() { }
    public Guid ArticleId { get; private set; }
    public Guid TenantId { get; private set; }
    public Guid? CategoryId { get; private set; }
    public string Title { get; private set; } = null!;
    public string? Summary { get; private set; }
    public string Body { get; private set; } = null!;
    public string Status { get; private set; } = "DRAFT";
    public string Visibility { get; private set; } = null!;
    public Guid AuthorAccountId { get; private set; }
    public DateTimeOffset? PublishedAt { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }
    public long Version { get; private set; }
    public ContentCategory? Category { get; private set; }
    public IReadOnlyCollection<ArticleAudience> Audiences => _audiences.AsReadOnly();
    public IReadOnlyCollection<ArticleMedia> Media => _media.AsReadOnly();

    public static Article Create(Guid tenantId, Guid authorAccountId, ContentCategory? category,
        string title, string? summary, string body, string visibility,
        IReadOnlyCollection<AudienceTarget> audiences, IReadOnlyCollection<MediaMetadata> media, DateTimeOffset now)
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
        article.Update(category, title, summary, body, visibility, audiences, media, now);
        return article;
    }

    public void EnsureVersion(long expected)
    {
        if (expected < 1 || Version != expected) throw new ContentStateException();
    }

    public void Update(ContentCategory? category, string title, string? summary, string body, string visibility,
        IReadOnlyCollection<AudienceTarget> audiences, IReadOnlyCollection<MediaMetadata> media, DateTimeOffset now)
    {
        if (Status != "DRAFT") throw new ContentStateException();
        ContentRules.Text(title, 300);
        ContentRules.Text(body, 1_000_000);
        ContentRules.OptionalText(summary, 10_000);
        ArgumentNullException.ThrowIfNull(audiences);
        ArgumentNullException.ThrowIfNull(media);
        if (visibility is not ("PUBLIC" or "MEMBERS_ONLY" or "TARGETED") ||
            (visibility == "TARGETED" ? audiences.Count == 0 : audiences.Count != 0) ||
            audiences.Count > 200 || media.Count > 50)
            throw new ArgumentException("Invalid visibility or child collection.");
        var nextAudience = audiences.Select(x => ArticleAudience.Create(ArticleId, x)).ToArray();
        if (nextAudience.Select(x => (x.AudienceType, x.AudienceId)).Distinct().Count() != nextAudience.Length)
            throw new ArgumentException("Duplicate audience.");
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
        // Preserve unchanged audience row identities and avoid transient unique-index collisions.
        _audiences.RemoveAll(old => !nextAudience.Any(x => x.AudienceType == old.AudienceType && x.AudienceId == old.AudienceId));
        _audiences.AddRange(nextAudience.Where(x => !_audiences.Any(old => old.AudienceType == x.AudienceType && old.AudienceId == x.AudienceId)));
        _media.Clear();
        _media.AddRange(nextMedia);
    }

    public void Publish(DateTimeOffset now)
    {
        if (Status != "DRAFT") throw new ContentStateException();
        if (now < UpdatedAt) throw new ArgumentException("Invalid publication timestamp.");
        ContentRules.Text(Title, 300);
        ContentRules.Text(Body, 1_000_000);
        if (Visibility == "TARGETED" && _audiences.Count == 0) throw new ArgumentException("Audience is required.");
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
