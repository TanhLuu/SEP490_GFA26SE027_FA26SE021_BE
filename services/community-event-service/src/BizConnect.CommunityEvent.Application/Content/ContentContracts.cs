using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Domain.Content;

namespace BizConnect.CommunityEvent.Application.Content;

public sealed record CategoryWriteRequest(string Name, string? Description = null);
public sealed record CategoryResponse(Guid CategoryId, Guid TenantId, string Name, string? Description, string Status, DateTimeOffset CreatedAt)
{
    public static CategoryResponse From(ContentCategory x) => new(x.CategoryId, x.TenantId, x.Name, x.Description, x.Status, x.CreatedAt);
}
public sealed record ArticleWriteRequest(string Title, string Body, string Visibility,
    Guid? CategoryId = null, string? Summary = null,
    IReadOnlyList<MediaMetadata>? Media = null, string BodyFormat = "TEXT", string? CoverObjectKey = null);
public sealed record ArticleUpdateRequest(long Version, ArticleWriteRequest Content);
public sealed record ArticleTransitionRequest(long Version);
public sealed record MediaResponse(Guid ArticleMediaId, string MediaType, string? FileName, string? ObjectKey, string? ExternalUrl, int SortOrder);
public sealed record ArticleResponse(Guid ArticleId, Guid TenantId, CategoryResponse? Category, string Title,
    string? Summary, string Body, string Status, string Visibility,
    IReadOnlyList<MediaResponse> Media, Guid AuthorAccountId, DateTimeOffset? PublishedAt, DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt, long Version, string BodyFormat = "TEXT", string? CoverObjectKey = null)
{
    public static ArticleResponse From(Article x) => new(x.ArticleId, x.TenantId,
        x.Category is null ? null : CategoryResponse.From(x.Category), x.Title, x.Summary, x.Body, x.Status,
        x.Visibility,
        x.Media.OrderBy(m => m.SortOrder).ThenBy(m => m.ArticleMediaId)
            .Select(m => new MediaResponse(m.ArticleMediaId, m.MediaType, m.FileName, m.ObjectKey, m.ExternalUrl, m.SortOrder)).ToArray(),
        x.AuthorAccountId, x.PublishedAt, x.CreatedAt, x.UpdatedAt, x.Version, x.BodyFormat, x.CoverObjectKey);
}
public sealed record ArticleSummary(Guid ArticleId, Guid TenantId, Guid? CategoryId, string? CategoryName,
    string Title, string? Summary, string Status, string Visibility, DateTimeOffset? PublishedAt,
    DateTimeOffset CreatedAt, long Version, string? CoverObjectKey = null);

public sealed class ContentQuery
{
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 20;
    public string? Search { get; set; }
    public string? Status { get; set; }
    public string? Visibility { get; set; }
    public Guid? CategoryId { get; set; }
    public DateTimeOffset? PublishedFrom { get; set; }
    public DateTimeOffset? PublishedTo { get; set; }

    public PageRequest Validate(bool consumer = false)
    {
        if (Search?.Length > 200 || Status is not (null or "DRAFT" or "PUBLISHED" or "ARCHIVED") ||
            Visibility is not (null or "PUBLIC" or "MEMBERS_ONLY") ||
            (consumer && Status is not (null or "PUBLISHED")) || CategoryId == Guid.Empty ||
            PublishedFrom > PublishedTo)
            throw new ArgumentException("Invalid content filter.");
        PublishedFrom = PublishedFrom?.ToUniversalTime();
        PublishedTo = PublishedTo?.ToUniversalTime();
        return new PageRequest(Page, PageSize);
    }
}

public interface IContentRepository
{
    Task<ContentCategory?> FindCategoryAsync(Guid tenantId, Guid categoryId, CancellationToken ct);
    Task<bool> CategoryNameExistsAsync(Guid tenantId, string name, Guid? exceptId, CancellationToken ct);
    Task<PageResult<CategoryResponse>> CategoriesAsync(Guid tenantId, PageRequest page, CancellationToken ct);
    void Add(ContentCategory category);
    void Add(Article article);
    void ExpectVersion(Article article, long version);
    Task<Article?> FindArticleAsync(Guid tenantId, Guid articleId, CancellationToken ct);
    Task<PageResult<ArticleSummary>> ArticlesAsync(Guid tenantId, ContentQuery filter, PageRequest page,
        ContentReaderContext? reader, CancellationToken ct);
    Task<bool> NeedsReaderVerificationAsync(Guid tenantId, ContentQuery filter, CancellationToken ct);
}
