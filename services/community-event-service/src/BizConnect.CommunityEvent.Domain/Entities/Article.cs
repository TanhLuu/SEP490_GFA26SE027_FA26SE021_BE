using BizConnect.CommunityEvent.Domain.Enums;

namespace BizConnect.CommunityEvent.Domain.Content;
public sealed class Article
{
    internal readonly List<ArticleMedia> _media = [];
    public Guid ArticleId { get; set; }
    public Guid TenantId { get; set; }
    public string Title { get; set; } = null!;
    public string? Summary { get; set; }
    public string Body { get; set; } = null!;
    public string BodyFormat { get; set; } = "TEXT";
    public string? CoverObjectKey { get; set; }
    public ArticleStatus Status { get; set; } = ArticleStatus.DRAFT;
    public ContentVisibility Visibility { get; set; }
    public Guid AuthorAccountId { get; set; }
    public DateTimeOffset? PublishedAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public long Version { get; set; }
    public IReadOnlyCollection<ArticleMedia> Media => _media.AsReadOnly();
}
