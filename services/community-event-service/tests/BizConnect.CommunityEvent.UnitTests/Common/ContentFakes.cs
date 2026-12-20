using System.Text.Json;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Content;
using BizConnect.CommunityEvent.Domain.Content;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.ValueObjects;
namespace BizConnect.CommunityEvent.UnitTests.Common;
internal sealed class ContentStore : IContentStore, IArticleFileStore, IArticleRevisionStore, IArticleReadStore, IArticleUploadMaintenanceStore
{
    internal Article SeedArticle(ArticleStatus status = ArticleStatus.DRAFT, ContentVisibility visibility = ContentVisibility.PUBLIC, IReadOnlyList<MediaMetadata>? media = null)
    {
        var article = TestData.Article(status, visibility, media);
        Articles.Add(article);
        return article;
    }

    public List<Article> Articles { get; } = [];
    public Dictionary<Guid, (ArticleFile File, byte[] Bytes)> Files { get; } = [];
    public List<ArticleRevision> Revisions { get; } = [];
    public Dictionary<(Guid Article, Guid Account), DateTimeOffset> Reads { get; } = [];
    public ContentReaderContext? LastReader { get; private set; }
    public int Lists { get; private set; }
    private readonly HashSet<Article> changed = [];
    public void Add(Article article) { article.Version = 1; Articles.Add(article); }
    public void Delete(Article article) => Articles.Remove(article);
    public void ExpectVersion(Article article, long version) { if (article.Version != version) throw new ConflictException(); changed.Add(article); }
    public void Save() { foreach (var a in changed) a.Version++; changed.Clear(); }
    public Task<Article?> FindArticleAsync(Guid tenantId, Guid articleId, CancellationToken ct) => Task.FromResult(Articles.SingleOrDefault(a => a.TenantId == tenantId && a.ArticleId == articleId));
    private IEnumerable<Article> Filter(Guid tenant, ContentQuery f) => Articles.Where(a => a.TenantId == tenant && (f.Search is null || a.Title.Contains(f.Search, StringComparison.OrdinalIgnoreCase)) && (f.Status is null || a.Status.ToString() == f.Status) && (f.Visibility is null || a.Visibility.ToString() == f.Visibility) && (f.PublishedFrom is null || a.PublishedAt >= f.PublishedFrom) && (f.PublishedTo is null || a.PublishedAt <= f.PublishedTo));
    public Task<bool> NeedsReaderVerificationAsync(Guid tenantId, ContentQuery filter, CancellationToken ct) => Task.FromResult(Filter(tenantId, filter).Any(a => a.Status == ArticleStatus.PUBLISHED && a.Visibility == ContentVisibility.MEMBERS_ONLY));
    public Task<PageResult<ArticleSummary>> ArticlesAsync(Guid tenantId, ContentQuery filter, PageRequest page, ContentReaderContext? reader, CancellationToken ct)
    {
        LastReader = reader; Lists++;
        var rows = Filter(tenantId, filter).Where(a => reader is null || ContentReadPolicy.CanRead(a, reader)).OrderByDescending(a => reader is null ? a.CreatedAt : a.PublishedAt).ThenBy(a => a.ArticleId).ToArray();
        return Task.FromResult(new PageResult<ArticleSummary>(rows.Skip(page.Offset).Take(page.PageSize).Select(a => new ArticleSummary(a.ArticleId, a.TenantId, a.Title, a.Summary, a.Status, a.Visibility, a.PublishedAt, a.CreatedAt, a.Version)).ToArray(), rows.Length, page.Page, page.PageSize));
    }
    public Task AddFileAsync(ArticleFile file, byte[] content, CancellationToken ct) { file.Size = content.Length; file.ObjectKey = file.FileId.ToString("D"); Files.Add(file.FileId, (file, content.ToArray())); return Task.CompletedTask; }
    public Task<int> PendingFilesAsync(Guid tenant, Guid actor, DateTimeOffset cutoff, CancellationToken ct) => Task.FromResult(Files.Values.Count(v => v.File.TenantId == tenant && v.File.UploadedByAccountId == actor && !v.File.Retained && v.File.CreatedAt >= cutoff));
    public Task<ArticleFile?> FindUploadAsync(Guid tenant, Guid id, Guid actor, string? fileName, bool image, CancellationToken ct) => Task.FromResult(Files.TryGetValue(id, out var x) && x.File.TenantId == tenant && x.File.UploadedByAccountId == actor && (fileName is null || fileName == x.File.FileName) && (!image || x.File.ContentType.StartsWith("image/")) ? x.File : null);
    public Task<ArticleFileDownload?> FileAsync(Guid tenant, Guid id, CancellationToken ct) => Task.FromResult(Files.TryGetValue(id, out var x) && x.File.TenantId == tenant ? new ArticleFileDownload(x.File.FileName, x.File.ContentType, x.Bytes.ToArray()) : null);
    public Task<bool> OwnFileAsync(Guid tenant, Guid id, Guid actor, CancellationToken ct) => Task.FromResult(Files.TryGetValue(id, out var x) && x.File.TenantId == tenant && x.File.UploadedByAccountId == actor);
    public void AddRevision(ArticleRevision revision) => Revisions.Add(revision);
    public Task<PageResult<ArticleRevisionSummary>> RevisionsAsync(Guid article, int page, CancellationToken ct)
    {
        var rows = Revisions.Where(r => r.ArticleId == article).OrderByDescending(r => r.Version).ToArray();
        return Task.FromResult(new PageResult<ArticleRevisionSummary>(rows.Skip((page - 1) * 20).Take(20).Select(r => new ArticleRevisionSummary(r.RevisionId, r.Version, r.SavedAt, r.EditedByAccountId)).ToArray(), rows.Length, page, 20));
    }
    public Task<ArticleRevisionView?> RevisionAsync(Guid article, Guid revision, CancellationToken ct)
    {
        var r = Revisions.SingleOrDefault(r => r.ArticleId == article && r.RevisionId == revision);
        return Task.FromResult(r is null ? null : new ArticleRevisionView(r.RevisionId, r.Version, r.SavedAt, r.EditedByAccountId, JsonSerializer.Deserialize<ArticleResponse>(r.Snapshot)!));
    }
    public Task RecordReadAsync(Guid article, Guid account, DateTimeOffset now, CancellationToken ct) { Reads.TryAdd((article, account), now); return Task.CompletedTask; }
    public Task<ArticleStatistics> StatisticsAsync(Guid article, CancellationToken ct) { var rows = Reads.Where(r => r.Key.Article == article).ToArray(); return Task.FromResult(new ArticleStatistics(rows.Length, rows.Length == 0 ? null : rows.Max(r => r.Value))); }
    public Task<int> CleanupFilesAsync(DateTimeOffset cutoff, CancellationToken ct) { var ids = Files.Where(p => !p.Value.File.Retained && p.Value.File.CreatedAt < cutoff).Select(p => p.Key).ToArray(); foreach (var id in ids) Files.Remove(id); return Task.FromResult(ids.Length); }
}
internal sealed class ContentMembership : IContentMembershipBoundary
{
    public ContentReaderContext Reader { get; set; } = new(TestData.Tenant, TestData.Account, TestData.Company, true, true, []);
    public bool ValidAudience { get; set; } = true;
    public Exception? Failure { get; set; }
    public Task<bool> ValidateAudienceAsync(Guid tenantId, AudienceTarget target, CancellationToken ct) => Failure is null ? Task.FromResult(ValidAudience) : Task.FromException<bool>(Failure);
    public Task<ContentReaderContext> ResolveReaderAsync(Guid tenantId, Guid accountId, Guid? companyId, CancellationToken ct) => Failure is null ? Task.FromResult(Reader) : Task.FromException<ContentReaderContext>(Failure);
}
