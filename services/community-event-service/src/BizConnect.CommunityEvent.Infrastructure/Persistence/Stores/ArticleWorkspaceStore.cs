using BizConnect.Storage;
using BizConnect.CommunityEvent.Domain.Enums;
using System.Text.Json;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Content;
using BizConnect.CommunityEvent.Domain.Content;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.CommunityEvent.Infrastructure.Persistence.Stores;
public sealed class ArticleWorkspaceStore(CommunityEventDbContext db, IPrivateFileStorage storage) : IArticleFileStore, IArticleRevisionStore, IArticleReadStore, IArticleUploadMaintenanceStore
{
    public async Task AddFileAsync(ArticleFile file, byte[] content, CancellationToken ct)
    {
        var stored = await storage.PutAsync("article", file.TenantId, file.FileId, content, ct);
        file.ObjectKey = stored.ObjectKey;
        file.ChecksumSha256 = stored.ChecksumSha256;
        file.Size = stored.Size;
        db.ArticleFiles.Add(file);
    }

    /// <summary>
    /// Deletes files older than the cutoff that nothing can show any more: no article attaches them (a duplicate
    /// shares its source's files, so each copy keeps them) and no saved revision lists them. That covers uploads
    /// never attached, files of deleted articles, and files a later edit removed once their history goes with the
    /// article. Readers can only download files their article currently attaches.
    /// </summary>
    public async Task<int> CleanupFilesAsync(DateTimeOffset cutoff, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var expired = await db.ArticleFiles.FromSqlInterpolated($"""
            SELECT f.* FROM article_files f
            WHERE f.created_at < {cutoff}
              AND NOT EXISTS (SELECT 1 FROM article_media m WHERE lower(m.object_key) = f.file_id::text)
              AND NOT EXISTS (
                  SELECT 1 FROM article_revisions r CROSS JOIN LATERAL jsonb_array_elements(r.snapshot -> 'Media') AS item(media)
                  WHERE lower(item.media ->> 'ObjectKey') = f.file_id::text)
            ORDER BY f.created_at LIMIT 500 FOR UPDATE OF f SKIP LOCKED
            """).ToArrayAsync(ct);
        db.ArticleFiles.RemoveRange(expired);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        foreach (var file in expired)
            await storage.DeleteAsync("article", file.TenantId, file.ObjectKey, ct);
        return expired.Length;
    }

    public Task<int> PendingFilesAsync(Guid tenant, Guid actor, DateTimeOffset cutoff, CancellationToken ct) => db.ArticleFiles.CountAsync(x => x.TenantId == tenant && x.UploadedByAccountId == actor && !x.Retained && x.CreatedAt >= cutoff, ct);
    public Task<ArticleFile?> FindUploadAsync(Guid tenant, Guid id, Guid actor, string? fileName, bool image, CancellationToken ct) => db.ArticleFiles.SingleOrDefaultAsync(x => x.FileId == id && x.TenantId == tenant && x.UploadedByAccountId == actor && x.FileName == fileName && (image ? x.ContentType.StartsWith("image/") : !x.ContentType.StartsWith("image/")), ct);
    public Task<bool> OwnFileAsync(Guid tenant, Guid id, Guid actor, CancellationToken ct) => db.ArticleFiles.AnyAsync(x => x.TenantId == tenant && x.FileId == id && x.UploadedByAccountId == actor, ct);
    public async Task<ArticleFileDownload?> FileAsync(Guid tenant, Guid id, CancellationToken ct)
    {
        var file = await db.ArticleFiles.AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == tenant && x.FileId == id, ct);
        return file is null ? null : new(file.FileName, file.ContentType, await storage.ReadAsync("article", tenant, file.ObjectKey, file.ChecksumSha256, file.Size, ct));
    }

    public void AddRevision(ArticleRevision revision) => db.ArticleRevisions.Add(revision);
    public async Task<PageResult<ArticleRevisionSummary>> RevisionsAsync(Guid article, int page, CancellationToken ct)
    {
        const int size = IArticleRevisionStore.RevisionPageSize;
        var query = db.ArticleRevisions.AsNoTracking().Where(x => x.ArticleId == article);
        var total = await query.LongCountAsync(ct);
        var items = await query.OrderByDescending(x => x.Version).Skip((page - 1) * size).Take(size).Select(x => new ArticleRevisionSummary(x.RevisionId, x.Version, x.SavedAt, x.EditedByAccountId)).ToArrayAsync(ct);
        return new(items, total, page, size);
    }

    public async Task<ArticleRevisionView?> RevisionAsync(Guid article, Guid revision, CancellationToken ct)
    {
        var row = await db.ArticleRevisions.AsNoTracking().SingleOrDefaultAsync(x => x.ArticleId == article && x.RevisionId == revision, ct);
        return row is null ? null : new(row.RevisionId, row.Version, row.SavedAt, row.EditedByAccountId, JsonSerializer.Deserialize<ArticleResponse>(row.Snapshot)!);
    }

    public async Task RecordReadAsync(Guid article, Guid account, DateTimeOffset now, CancellationToken ct) => await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO article_reads (article_id,account_id,last_read_at) VALUES ({article},{account},{now}) ON CONFLICT (article_id,account_id) DO UPDATE SET last_read_at = GREATEST(article_reads.last_read_at,EXCLUDED.last_read_at)", ct);
    public async Task<ArticleStatistics> StatisticsAsync(Guid article, CancellationToken ct)
    {
        var query = db.ArticleReads.AsNoTracking().Where(x => x.ArticleId == article);
        return await query.GroupBy(x => x.ArticleId).Select(g => new ArticleStatistics(g.LongCount(), g.Max(x => (DateTimeOffset? )x.LastReadAt))).SingleOrDefaultAsync(ct) ?? new(0, null);
    }
}
