using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Integration;
using BizConnect.CommunityEvent.Application.Security;
using BizConnect.CommunityEvent.Domain.Content;

namespace BizConnect.CommunityEvent.Application.Content;

public sealed record ArticleFileView(Guid FileId, string FileName, string ContentType, int Size, string MediaType);
public sealed record ArticleFileDownload(string FileName, string ContentType, byte[] Content);
public sealed record ArticleRevisionView(Guid RevisionId, long Version, DateTimeOffset SavedAt, Guid EditedByAccountId, ArticleResponse Content);
public sealed record ArticleRevisionSummary(Guid RevisionId, long Version, DateTimeOffset SavedAt, Guid EditedByAccountId);
public sealed record ArticleStatistics(long UniqueReaders, DateTimeOffset? LastReadAt);

public interface IArticleWorkspaceStore
{
    void AddFile(ArticleFile file);
    Task<int> PendingFilesAsync(Guid tenant, Guid actor, CancellationToken ct);
    Task ValidateFilesAsync(Guid tenant, Guid actor, IReadOnlyList<MediaMetadata> media, IReadOnlyList<string> existing, CancellationToken ct);
    Task<ArticleFileDownload?> FileAsync(Guid tenant, Guid file, CancellationToken ct);
    Task<bool> OwnFileAsync(Guid tenant, Guid file, Guid actor, CancellationToken ct);
    void Capture(Article article, Guid editor, DateTimeOffset now);
    void Delete(Article article);
    Task<IReadOnlyList<ArticleRevisionSummary>> RevisionsAsync(Guid article, int page, CancellationToken ct);
    Task<ArticleRevisionView?> RevisionAsync(Guid article, Guid revision, CancellationToken ct);
    Task RecordReadAsync(Guid article, Guid account, DateTimeOffset now, CancellationToken ct);
    Task<ArticleStatistics> StatisticsAsync(Guid article, CancellationToken ct);
    Task<IReadOnlyList<CategoryResponse>> ReaderCategoriesAsync(Guid tenant, ContentReaderContext reader, CancellationToken ct);
}

public sealed class ArticleWorkspaceService(IArticleWorkspaceStore store, IContentRepository articles,
    ICommunityUnitOfWork unit, ICommunityAccessAuthorizer access, ICurrentActor actor,
    ContentPreparation preparation, TimeProvider clock)
{
    private Guid Account => actor.AccountId ?? throw new UnauthenticatedException();
    public async Task<Article> ReadableAsync(Guid tenant, Guid id, bool management, bool anonymous, CancellationToken ct)
    {
        if (management) access.EnsureTenantPermission(tenant, CommunityPermissions.CONTENT_READ);
        else if (!anonymous) preparation.ConsumerAccount();
        var article = await articles.FindArticleAsync(tenant, id, ct) ?? throw new NotFoundException();
        if (management) return article;
        if (anonymous)
        {
            if (article.Status != "PUBLISHED" || article.Visibility != "PUBLIC") throw new NotFoundException();
        }
        else
        {
            var reader = ContentReadPolicy.NeedsVerification(article)
                ? await preparation.Reader(tenant, Account, ct) : ContentReaderContext.AccountOnly(tenant, Account);
            if (!ContentReadPolicy.CanRead(article, reader)) throw new NotFoundException();
        }
        return article;
    }

    public async Task<ArticleFileView> UploadAsync(Guid tenant, string name, string mediaType, byte[] bytes, CancellationToken ct)
    {
        access.EnsureTenantPermission(tenant, CommunityPermissions.CONTENT_MANAGE);
        name = Path.GetFileName(name.Replace('\\', '/'));
        if (name.Length is < 1 or > 200 || name.Any(char.IsControl) || bytes.Length is < 4 or > 10485760)
            throw new ArgumentException("Invalid file name or file exceeds 10 MiB.");
        var ext = Path.GetExtension(name).ToLowerInvariant();
        var valid = mediaType switch
        {
            "image/png" => ext == ".png" && bytes.Length >= 8 && bytes.AsSpan(0,8).SequenceEqual(new byte[] {137,80,78,71,13,10,26,10}),
            "image/jpeg" => ext is ".jpg" or ".jpeg" && bytes[0] == 255 && bytes[1] == 216 && bytes[2] == 255,
            "image/webp" => ext == ".webp" && bytes.Length >= 12 && bytes.AsSpan(0,4).SequenceEqual("RIFF"u8) && bytes.AsSpan(8,4).SequenceEqual("WEBP"u8),
            "application/pdf" => ext == ".pdf" && bytes.AsSpan(0,4).SequenceEqual("%PDF"u8),
            "application/vnd.openxmlformats-officedocument.wordprocessingml.document" => ext == ".docx" && ArticleFileValidation.SafeDocument(bytes,"word/document.xml"),
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet" => ext == ".xlsx" && ArticleFileValidation.SafeDocument(bytes,"xl/workbook.xml"),
            _ => false
        };
        if (!valid || mediaType.StartsWith("image/") && !ArticleFileValidation.SafeImage(bytes,mediaType))
            throw new ArgumentException("Supported files: PNG, JPEG, WebP, PDF, DOCX, XLSX; images up to 8000 pixels per side and 32 megapixels.");
        if (await store.PendingFilesAsync(tenant, Account, ct) >= 50) throw new ArgumentException("Too many unused uploads; save your article before uploading more.");
        var file = new ArticleFile { FileId = Guid.NewGuid(), TenantId = tenant, UploadedByAccountId = Account,
            FileName = name, ContentType = mediaType, Content = bytes, CreatedAt = clock.GetUtcNow() };
        store.AddFile(file); await unit.SaveChangesAsync(ct);
        return new(file.FileId,name,mediaType,bytes.Length,mediaType.StartsWith("image/") ? "IMAGE" : "FILE");
    }

    public async Task<ArticleFileDownload> DraftFileAsync(Guid tenant, Guid file, CancellationToken ct)
    {
        access.EnsureTenantPermission(tenant, CommunityPermissions.CONTENT_MANAGE);
        if (!await store.OwnFileAsync(tenant, file, Account, ct)) throw new NotFoundException();
        return await store.FileAsync(tenant,file,ct) ?? throw new NotFoundException();
    }
    public async Task<ArticleFileDownload> DownloadAsync(Guid tenant, Guid id, Guid file, bool management, bool anonymous, CancellationToken ct)
    {
        var article = await ReadableAsync(tenant,id,management,anonymous,ct);
        if (!article.Media.Any(x => x.ObjectKey == file.ToString("D") && x.MediaType is "IMAGE" or "FILE")) throw new NotFoundException();
        return await store.FileAsync(tenant,file,ct) ?? throw new NotFoundException();
    }
    public async Task<ArticleResponse> RestoreAsync(Guid tenant, Guid id, long version, CancellationToken ct)
    {
        access.EnsureTenantPermission(tenant,CommunityPermissions.CONTENT_MANAGE);
        var article = await articles.FindArticleAsync(tenant,id,ct) ?? throw new NotFoundException();
        article.EnsureVersion(version); articles.ExpectVersion(article,version);
        store.Capture(article,Account,clock.GetUtcNow()); article.Restore(clock.GetUtcNow());
        await unit.SaveChangesAsync(ct); return ArticleResponse.From(article);
    }
    public async Task DeleteAsync(Guid tenant, Guid id, long version, CancellationToken ct)
    {
        access.EnsureTenantPermission(tenant,CommunityPermissions.CONTENT_MANAGE);
        var article = await articles.FindArticleAsync(tenant,id,ct) ?? throw new NotFoundException();
        article.EnsureVersion(version);
        if (article.Status != "DRAFT") throw new ContentStateException();
        articles.ExpectVersion(article,version); store.Delete(article); await unit.SaveChangesAsync(ct);
    }
    public async Task<IReadOnlyList<ArticleRevisionSummary>> RevisionsAsync(Guid tenant, Guid id, int page, CancellationToken ct)
    {
        await ReadableAsync(tenant,id,true,false,ct);
        if (page is < 1 or > 10000) throw new ArgumentException("Invalid page.");
        return await store.RevisionsAsync(id,page,ct);
    }
    public async Task<ArticleRevisionView> RevisionAsync(Guid tenant, Guid id, Guid revision, CancellationToken ct)
    { await ReadableAsync(tenant,id,true,false,ct); return await store.RevisionAsync(id,revision,ct) ?? throw new NotFoundException(); }
    public async Task<ArticleStatistics> StatisticsAsync(Guid tenant, Guid id, CancellationToken ct)
    { await ReadableAsync(tenant,id,true,false,ct); return await store.StatisticsAsync(id,ct); }
    public async Task ReadAsync(Guid tenant, Guid id, CancellationToken ct)
    { await ReadableAsync(tenant,id,false,false,ct); await store.RecordReadAsync(id,Account,clock.GetUtcNow(),ct); }
    public async Task<IReadOnlyList<CategoryResponse>> ReaderCategoriesAsync(Guid tenant, CancellationToken ct)
    {
        var account = preparation.ConsumerAccount();
        var reader = await articles.NeedsReaderVerificationAsync(tenant,new ContentQuery(),ct)
            ? await preparation.Reader(tenant,account,ct) : ContentReaderContext.AccountOnly(tenant,account);
        return await store.ReaderCategoriesAsync(tenant,reader,ct);
    }
}
