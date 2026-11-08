using BizConnect.CommunityEvent.Domain.ValueObjects;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Content;
using BizConnect.CommunityEvent.Domain.Rules;
using BizConnect.CommunityEvent.Application.Common;

namespace BizConnect.CommunityEvent.Application.Features.Content;
public sealed record ArticleFileView(Guid FileId, string FileName, string ContentType, int Size, ArticleMediaType MediaType);
public sealed record ArticleFileDownload(string FileName, string ContentType, byte[] Content);
public sealed record ArticleRevisionView(Guid RevisionId, long Version, DateTimeOffset SavedAt, Guid EditedByAccountId, ArticleResponse Content);
public sealed record ArticleRevisionSummary(Guid RevisionId, long Version, DateTimeOffset SavedAt, Guid EditedByAccountId);
/// <param name="MemberCount">Owner accounts of the association's active member companies (the read-rate denominator); null when unavailable.</param>
public sealed record ArticleStatistics(long UniqueReaders, DateTimeOffset? LastReadAt, int? MemberCount = null);
public interface IArticleFileStore
{
    Task AddFileAsync(ArticleFile file, byte[] content, CancellationToken ct);
    Task<int> PendingFilesAsync(Guid tenant, Guid actor, DateTimeOffset cutoff, CancellationToken ct);
    Task<ArticleFile?> FindUploadAsync(Guid tenant, Guid id, Guid actor, string? fileName, bool image, CancellationToken ct);
    Task<ArticleFileDownload?> FileAsync(Guid tenant, Guid id, CancellationToken ct);
    Task<bool> OwnFileAsync(Guid tenant, Guid id, Guid actor, CancellationToken ct);
}

public interface IArticleRevisionStore
{
    void AddRevision(ArticleRevision revision);
    Task<IReadOnlyList<ArticleRevisionSummary>> RevisionsAsync(Guid article, int page, CancellationToken ct);
    Task<ArticleRevisionView?> RevisionAsync(Guid article, Guid revision, CancellationToken ct);
}

public interface IArticleReadStore
{
    Task RecordReadAsync(Guid article, Guid account, DateTimeOffset now, CancellationToken ct);
    Task<ArticleStatistics> StatisticsAsync(Guid article, CancellationToken ct);
}

public interface IArticleUploadMaintenanceStore
{
    Task<int> CleanupFilesAsync(DateTimeOffset cutoff, CancellationToken ct);
}

public sealed record ArticleWriteRequest(string Title, string Body, [property: System.Text.Json.Serialization.JsonRequired] ContentVisibility Visibility, string? Summary = null, IReadOnlyList<MediaMetadata>? Media = null, string BodyFormat = "TEXT", string? CoverObjectKey = null);
public sealed record ArticleUpdateRequest(long Version, ArticleWriteRequest Content);
/// <param name="NotifyMembers">Publish only: whether members get an in-app notice; other transitions ignore it.</param>
public sealed record ArticleTransitionRequest(long Version, bool NotifyMembers = true);
public sealed record MediaResponse(Guid ArticleMediaId, ArticleMediaType MediaType, string? FileName, string? ObjectKey, string? ExternalUrl, int SortOrder);
public sealed record ArticleResponse(Guid ArticleId, Guid TenantId, string Title, string? Summary, string Body, ArticleStatus Status, ContentVisibility Visibility, IReadOnlyList<MediaResponse> Media, Guid AuthorAccountId, DateTimeOffset? PublishedAt, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt, long Version, string BodyFormat = "TEXT", string? CoverObjectKey = null)
{
    public static ArticleResponse From(Article x) => new(x.ArticleId, x.TenantId, x.Title, x.Summary, x.Body, x.Status, x.Visibility, x.Media.OrderBy(m => m.SortOrder).ThenBy(m => m.ArticleMediaId).Select(m => new MediaResponse(m.ArticleMediaId, m.MediaType, m.FileName, m.ObjectKey, m.ExternalUrl, m.SortOrder)).ToArray(), x.AuthorAccountId, x.PublishedAt, x.CreatedAt, x.UpdatedAt, x.Version, x.BodyFormat, x.CoverObjectKey);
}

public sealed record ArticleSummary(Guid ArticleId, Guid TenantId, string Title, string? Summary, ArticleStatus Status, ContentVisibility Visibility, DateTimeOffset? PublishedAt, DateTimeOffset CreatedAt, long Version, string? CoverObjectKey = null);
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
        if (Search?.Length > 200 || (Status is not null && !EnumText.IsDefined<ArticleStatus>(Status)) || (Visibility is not null && !EnumText.IsDefined<ContentVisibility>(Visibility)) || (consumer && Status is not null && Status != nameof(ArticleStatus.PUBLISHED)) || PublishedFrom > PublishedTo)
            throw new ArgumentException("Invalid content filter.");
        PublishedFrom = PublishedFrom?.ToUniversalTime();
        PublishedTo = PublishedTo?.ToUniversalTime();
        return new PageRequest(Page, PageSize);
    }
}

public interface IContentStore
{
    void Add(Article article);
    void Delete(Article article);
    void ExpectVersion(Article article, long version);
    Task<Article?> FindArticleAsync(Guid tenantId, Guid articleId, CancellationToken ct);
    Task<PageResult<ArticleSummary>> ArticlesAsync(Guid tenantId, ContentQuery filter, PageRequest page, ContentReaderContext? reader, CancellationToken ct);
    Task<bool> NeedsReaderVerificationAsync(Guid tenantId, ContentQuery filter, CancellationToken ct);
}

// Authoritative, per-request context. JWT company/tenant claims alone never prove membership.
// A connector must verify account-to-company association and active membership in this tenant.
public sealed record ContentReaderContext(Guid TenantId, Guid AccountId, Guid? CompanyId, bool CompanyUsable, bool ActiveMembership, IReadOnlyList<Guid> MembershipPackageIds)
{
    public static ContentReaderContext AccountOnly(Guid tenantId, Guid accountId) => new(tenantId, accountId, null, false, false, []);
}

public interface IContentMembershipBoundary
{
    // Survey MEMBERSHIP_PACKAGE: target exists within this tenant.
    // False means invalid. Transport failures/timeouts must become ExternalDependencyUnavailableException.
    Task<bool> ValidateAudienceAsync(Guid tenantId, AudienceTarget target, CancellationToken ct);
    async Task<bool> ValidateAudiencesAsync(Guid tenantId, IReadOnlyList<AudienceTarget> targets, CancellationToken ct)
    {
        foreach (var target in targets)
            if (!await ValidateAudienceAsync(tenantId, target, ct))
                return false;
        return true;
    }

    Task<ContentReaderContext> ResolveReaderAsync(Guid tenantId, Guid accountId, Guid? companyId, CancellationToken ct);
}

// Explicitly unavailable, never a permissive fake. Replace only with a real authenticated connector.
public sealed class UnavailableContentMembershipBoundary : IContentMembershipBoundary
{
    public Task<bool> ValidateAudienceAsync(Guid tenantId, AudienceTarget target, CancellationToken ct) => throw new ExternalDependencyUnavailableException();
    public Task<ContentReaderContext> ResolveReaderAsync(Guid tenantId, Guid accountId, Guid? companyId, CancellationToken ct) => throw new ExternalDependencyUnavailableException();
}
