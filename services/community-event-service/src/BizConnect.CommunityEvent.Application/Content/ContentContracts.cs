using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Domain.Content;

namespace BizConnect.CommunityEvent.Application.Content;

public sealed record ArticleWriteRequest(string Title, string Body, string Visibility,
    string? Summary = null,
    IReadOnlyList<MediaMetadata>? Media = null, string BodyFormat = "TEXT", string? CoverObjectKey = null);
public sealed record ArticleUpdateRequest(long Version, ArticleWriteRequest Content);
public sealed record ArticleTransitionRequest(long Version);
public sealed record MediaResponse(Guid ArticleMediaId, string MediaType, string? FileName, string? ObjectKey, string? ExternalUrl, int SortOrder);
public sealed record ArticleResponse(Guid ArticleId, Guid TenantId, string Title,
    string? Summary, string Body, string Status, string Visibility,
    IReadOnlyList<MediaResponse> Media, Guid AuthorAccountId, DateTimeOffset? PublishedAt, DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt, long Version, string BodyFormat = "TEXT", string? CoverObjectKey = null)
{
    public static ArticleResponse From(Article x) => new(x.ArticleId, x.TenantId,
        x.Title, x.Summary, x.Body, x.Status,
        x.Visibility,
        x.Media.OrderBy(m => m.SortOrder).ThenBy(m => m.ArticleMediaId)
            .Select(m => new MediaResponse(m.ArticleMediaId, m.MediaType, m.FileName, m.ObjectKey, m.ExternalUrl, m.SortOrder)).ToArray(),
        x.AuthorAccountId, x.PublishedAt, x.CreatedAt, x.UpdatedAt, x.Version, x.BodyFormat, x.CoverObjectKey);
}
public sealed record ArticleSummary(Guid ArticleId, Guid TenantId,
    string Title, string? Summary, string Status, string Visibility, DateTimeOffset? PublishedAt,
    DateTimeOffset CreatedAt, long Version, string? CoverObjectKey = null);

public sealed class ContentQuery
{
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 20;
    public string? Search { get; set; }
    public string? Status { get; set; }
    public string? Visibility { get; set; }
    public DateTimeOffset? PublishedFrom { get; set; }
    public DateTimeOffset? PublishedTo { get; set; }

    public PageRequest Validate(bool consumer = false)
    {
        if (Search?.Length > 200 || Status is not (null or "DRAFT" or "PUBLISHED" or "ARCHIVED") ||
            Visibility is not (null or "PUBLIC" or "MEMBERS_ONLY") ||
            (consumer && Status is not (null or "PUBLISHED")) ||
            PublishedFrom > PublishedTo)
            throw new ArgumentException("Invalid content filter.");
        PublishedFrom = PublishedFrom?.ToUniversalTime();
        PublishedTo = PublishedTo?.ToUniversalTime();
        return new PageRequest(Page, PageSize);
    }
}

public interface IContentRepository
{
    void Add(Article article);
    void ExpectVersion(Article article, long version);
    Task<Article?> FindArticleAsync(Guid tenantId, Guid articleId, CancellationToken ct);
    Task<PageResult<ArticleSummary>> ArticlesAsync(Guid tenantId, ContentQuery filter, PageRequest page,
        ContentReaderContext? reader, CancellationToken ct);
    Task<bool> NeedsReaderVerificationAsync(Guid tenantId, ContentQuery filter, CancellationToken ct);
}
