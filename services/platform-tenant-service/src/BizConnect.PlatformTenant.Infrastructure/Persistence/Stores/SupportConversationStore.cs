
using Microsoft.EntityFrameworkCore;
using BizConnect.PlatformTenant.Application.Features.SupportRequests;

using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;

namespace BizConnect.PlatformTenant.Infrastructure.Persistence.Stores;
public sealed class SupportConversationStore(PlatformTenantDbContext db) : ISupportMessageStore, ISupportAttachmentStore, ISupportWriteStore
{
    public async Task<T> InTransactionAsync<T>(Func<Task<T>> work, CancellationToken ct)
    {
        await using var tx = db.Database.CurrentTransaction is null ? await db.Database.BeginTransactionAsync(ct) : null;
        var result = await work();
        if (tx is not null)
            await tx.CommitAsync(ct);
        return result;
    }

    public async Task<SupportRequest?> LockAsync(Guid? tenant, Guid id, CancellationToken ct)
    {
        var query = db.SupportRequests.AsQueryable();
        if (db.Database.IsNpgsql())
            query = db.SupportRequests.FromSqlInterpolated($"SELECT * FROM support_requests WHERE support_request_id={id} FOR UPDATE");
        var request = await query.SingleOrDefaultAsync(x => x.SupportRequestId == id && (tenant == null || x.TenantId == tenant), ct);
        if (request is not null)
            await db.Entry(request).ReloadAsync(ct);
        return request;
    }

    public Task<SupportMessage?> ExistingAsync(Guid id, Guid actor, Guid client, CancellationToken ct) => db.SupportMessages.SingleOrDefaultAsync(x => x.SupportRequestId == id && x.AuthorAccountId == actor && x.ClientRequestId == client, ct);
    public Task<SupportAuthorRole?> LastAuthorAsync(Guid id, CancellationToken ct) => db.SupportMessages.AsNoTracking().Where(x => x.SupportRequestId == id && x.AuthorRole != SupportAuthorRole.SYSTEM).OrderByDescending(x => x.CreatedAt).ThenByDescending(x => x.MessageId).Select(x => (SupportAuthorRole?)x.AuthorRole).FirstOrDefaultAsync(ct);
    public Task<SupportAttachment[]> PendingAsync(Guid id, Guid actor, Guid[] ids, CancellationToken ct) => db.SupportAttachments.Where(x => ids.Contains(x.AttachmentId) && x.SupportRequestId == id && x.UploadedByAccountId == actor && x.MessageId == null).ToArrayAsync(ct);
    public Task<int> PendingCountAsync(Guid id, Guid actor, CancellationToken ct) => db.SupportAttachments.CountAsync(x => x.SupportRequestId == id && x.UploadedByAccountId == actor && x.MessageId == null, ct);
    public Task<SupportAttachment?> FindAsync(Guid id, Guid attachment, Guid actor, CancellationToken ct) => db.SupportAttachments.AsNoTracking().SingleOrDefaultAsync(x => x.SupportRequestId == id && x.AttachmentId == attachment && (x.MessageId != null || x.UploadedByAccountId == actor), ct);
    public Task<SupportAttachment[]> LockExpiredAsync(DateTimeOffset cutoff, CancellationToken ct) => db.SupportAttachments.FromSqlInterpolated($"SELECT * FROM support_attachments WHERE message_id IS NULL AND created_at < {cutoff} ORDER BY created_at LIMIT 500 FOR UPDATE SKIP LOCKED").ToArrayAsync(ct);
    public void Add(object entity) => db.Add(entity);
    public void Remove(SupportAttachment[] attachments) => db.SupportAttachments.RemoveRange(attachments);
    public async Task SaveAsync(CancellationToken ct) => await db.SaveChangesAsync(ct);
    public async Task<SupportMessagePage> MessagesAsync(Guid id, int page, int size, CancellationToken ct)
    {
        var query = db.SupportMessages.AsNoTracking().Where(x => x.SupportRequestId == id);
        var total = await query.CountAsync(ct);
        var messages = await query.OrderByDescending(x => x.CreatedAt).ThenByDescending(x => x.MessageId).Skip((page - 1) * size).Take(size).ToArrayAsync(ct);
        var ids = messages.Select(x => x.MessageId).ToArray();
        var attachments = await db.SupportAttachments.AsNoTracking().Where(x => x.MessageId != null && ids.Contains(x.MessageId.Value)).Select(x => new { x.MessageId, x.AttachmentId, x.FileName, x.ContentType }).ToArrayAsync(ct);
        return new(messages.Select(x => new SupportMessageView(x.MessageId, x.AuthorAccountId, x.AuthorRole.ToString(), x.Kind.ToString(), x.Body, x.CreatedAt, attachments.Where(a => a.MessageId == x.MessageId).Select(a => new SupportAttachmentView(a.AttachmentId, a.FileName, a.ContentType)).ToArray())).ToArray(), page, size, total);
    }
}
