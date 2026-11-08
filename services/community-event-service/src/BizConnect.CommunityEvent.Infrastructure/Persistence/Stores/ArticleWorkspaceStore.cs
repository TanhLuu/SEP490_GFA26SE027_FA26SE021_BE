using BizConnect.Storage;
using BizConnect.CommunityEvent.Domain.Enums;
using System.Text.Json;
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

    public async Task<int> CleanupFilesAsync(DateTimeOffset cutoff, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var expired = await db.ArticleFiles.FromSqlInterpolated($"SELECT * FROM article_files WHERE NOT retained AND created_at < {cutoff} ORDER BY created_at LIMIT 500 FOR UPDATE SKIP LOCKED").ToArrayAsync(ct);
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
    public async Task<IReadOnlyList<ArticleRevisionSummary>> RevisionsAsync(Guid article, int page, CancellationToken ct)
    {
        return await db.ArticleRevisions.AsNoTracking().Where(x => x.ArticleId == article).OrderByDescending(x => x.Version).Skip((page - 1) * 20).Take(20).Select(x => new ArticleRevisionSummary(x.RevisionId, x.Version, x.SavedAt, x.EditedByAccountId)).ToArrayAsync(ct);
    }

    public async Task<ArticleRevisionView?> RevisionAsync(Guid article, Guid revision, CancellationToken ct)
    {
        var row = await db.ArticleRevisions.AsNoTracking().SingleOrDefaultAsync(x => x.ArticleId == article && x.RevisionId == revision, ct);
        return row is null ? null : new(row.RevisionId, row.Version, row.SavedAt, row.EditedByAccountId, JsonSerializer.Deserialize<ArticleResponse>(row.Snapshot)!);
    }

    public async Task RecordReadAsync(Guid article, Guid account, DateTimeOffset now, CancellationToken ct) => await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO article_reads (article_id,account_id,first_read_at,last_read_at) VALUES ({article},{account},{now},{now}) ON CONFLICT (article_id,account_id) DO UPDATE SET last_read_at = GREATEST(article_reads.last_read_at,EXCLUDED.last_read_at)", ct);
    public async Task<ArticleStatistics> StatisticsAsync(Guid article, CancellationToken ct)
    {
        var query = db.ArticleReads.AsNoTracking().Where(x => x.ArticleId == article);
        return await query.GroupBy(x => x.ArticleId).Select(g => new ArticleStatistics(g.LongCount(), g.Max(x => (DateTimeOffset? )x.LastReadAt), null)).SingleOrDefaultAsync(ct) ?? new(0, null);
    }
}
