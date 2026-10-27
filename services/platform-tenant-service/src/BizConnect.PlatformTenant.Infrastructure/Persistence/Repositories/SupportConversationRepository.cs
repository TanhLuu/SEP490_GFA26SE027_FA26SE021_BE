using BizConnect.Storage;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Support;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Domain.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.PlatformTenant.Infrastructure.Persistence.Repositories;

public sealed class SupportConversationRepository(PlatformTenantDbContext db, IPrivateFileStorage storage) : ISupportConversationRepository
{
    public const string NoticeEvent = "platform.support.notification.v1";
    internal static SupportMessage AddActivity(PlatformTenantDbContext db, SupportRequest request, Guid? actor, string role,
        string kind, string body, DateTimeOffset now, Guid? clientId = null, string? hash = null)
    {
        var message = new SupportMessage { MessageId = Guid.NewGuid(), SupportRequestId = request.SupportRequestId,
            AuthorAccountId = actor, AuthorRole = Enum.Parse<SupportAuthorRole>(role), Kind = Enum.Parse<SupportMessageKind>(kind), Body = body, CreatedAt = now, ClientRequestId = clientId, InputHash = hash };
        db.SupportMessages.Add(message);
        db.OutboxMessages.Add(OutboxMessage.Create(message.MessageId, NoticeEvent, "SupportRequest", request.SupportRequestId, 1,
            JsonSerializer.Serialize(new { request.TenantId, RequestId = request.SupportRequestId, MessageId = message.MessageId,
                // Side to notify: the platform for requester activity, otherwise the requester side.
                Side = request.RecipientTenantId is not null ? (role == "BUSINESS" ? "AA_RECEIVER" : "BUSINESS") : (role is "AA" or "BUSINESS" ? "SA" : "AA"),
                request.RecipientTenantId, CompanyId = request.RequesterCompanyId, request.RequesterAccountId }), now));
        return message;
    }
    private async Task<SupportRequest> LockedAsync(Guid? tenant, Guid id, CancellationToken ct)
    {
        var query = db.SupportRequests.AsQueryable();
        if (db.Database.IsNpgsql()) query = db.SupportRequests.FromSqlInterpolated($"SELECT * FROM support_requests WHERE support_request_id={id} FOR UPDATE");
        var request = await query.SingleOrDefaultAsync(x => x.SupportRequestId == id && (tenant == null || x.TenantId == tenant), ct)
            ?? throw new NotFoundException("Support request was not found.");
        await db.Entry(request).ReloadAsync(ct);
        return request;
    }
    public async Task<SupportRequestResponse> ApplyAsync(Guid? tenantId, Guid id, Guid actor, string role, string action,
        SupportReplyInput input, DateTimeOffset now, CancellationToken ct)
    {
        await using var tx = db.Database.CurrentTransaction is null ? await db.Database.BeginTransactionAsync(ct) : null;
        var request = await LockedAsync(tenantId, id, ct);
        var ids = (input.AttachmentIds ?? []).Order().ToArray();
        var body = input.Body.Trim();
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new { role, action, body, ids })))).ToLowerInvariant();
        var existing = await db.SupportMessages.SingleOrDefaultAsync(x => x.SupportRequestId == id && x.AuthorAccountId == actor && x.ClientRequestId == input.ClientRequestId, ct);
        if (existing is not null)
        {
            if (existing.InputHash != hash) throw new ConflictException("This reply key belongs to different content.");
            if (tx is not null) await tx.CommitAsync(ct); return SupportRepository.Map(request);
        }
        if (request.Version != input.Version) throw new ConflictException("Support request changed. Reload before replying.");
        var attachments = await db.SupportAttachments.Where(x => ids.Contains(x.AttachmentId) && x.SupportRequestId == id
            && x.UploadedByAccountId == actor && x.MessageId == null).ToArrayAsync(ct);
        if (attachments.Length != ids.Length) throw new ApplicationValidationException("Attachments must belong to this request and account.");
        try
        {
            var receiver = role == "SA" && request.RecipientTenantId is null || role == "AA" && request.RecipientTenantId is not null;
            switch (action)
            {
                case "REPLY": request.Reply(receiver); break;
                case "RESOLVE" when receiver: request.Resolve(now, body); break;
                case "REOPEN" when !receiver && role is "AA" or "BUSINESS": request.Reopen(); break;
                default: throw new ApplicationValidationException("Unsupported support action.");
            }
            request.AdvanceVersion();
            AddActivity(db, request, actor, role, action, body, now, input.ClientRequestId, hash);
            var message = db.ChangeTracker.Entries<SupportMessage>().Single(x => x.State == EntityState.Added && x.Entity.ClientRequestId == input.ClientRequestId).Entity;
            foreach (var attachment in attachments) attachment.MessageId = message.MessageId;
            await db.SaveChangesAsync(ct); if (tx is not null) await tx.CommitAsync(ct);
            return SupportRepository.Map(request);
        }
        catch (DomainValidationException ex) { throw new ConflictException(ex.Message, ex); }
    }
    public async Task<SupportMessagePage> MessagesAsync(Guid id, int page, int size, CancellationToken ct)
    {
        var query = db.SupportMessages.AsNoTracking().Where(x => x.SupportRequestId == id);
        var total = await query.CountAsync(ct);
        var messages = await query.OrderByDescending(x => x.CreatedAt).ThenByDescending(x => x.MessageId).Skip((page - 1) * size).Take(size).ToArrayAsync(ct);
        var ids = messages.Select(x => x.MessageId).ToArray();
        var attachments = await db.SupportAttachments.AsNoTracking().Where(x => x.MessageId != null && ids.Contains(x.MessageId.Value))
            .Select(x => new { x.MessageId, x.AttachmentId, x.FileName, x.ContentType }).ToArrayAsync(ct);
        return new(messages.Select(x => new SupportMessageView(x.MessageId, x.AuthorAccountId, x.AuthorRole.ToString(), x.Kind.ToString(), x.Body, x.CreatedAt,
            attachments.Where(a => a.MessageId == x.MessageId).Select(a => new SupportAttachmentView(a.AttachmentId,a.FileName,a.ContentType)).ToArray())).ToArray(), page, size, total);
    }
    public async Task<SupportAttachmentView> UploadAsync(Guid? tenant, Guid id, Guid actor, bool requester, string fileName, string mediaType, byte[] content, DateTimeOffset now, CancellationToken ct)
    {
        await using var tx = db.Database.CurrentTransaction is null ? await db.Database.BeginTransactionAsync(ct) : null;
        var request = await LockedAsync(tenant, id, ct);
        // Only the requester may add images to a resolved request (to reopen it with evidence).
        if (!requester && request.Status == SupportRequestStatus.RESOLVED) throw new ConflictException("This request cannot receive files.");
        if (await db.SupportAttachments.CountAsync(x => x.SupportRequestId == id && x.UploadedByAccountId == actor && x.MessageId == null, ct) >= 6)
            throw new ApplicationValidationException("Too many pending images. Send the existing images first.");
        var attachment = new SupportAttachment { AttachmentId = Guid.NewGuid(), SupportRequestId = id, UploadedByAccountId = actor,
            FileName = fileName, ContentType = mediaType, CreatedAt = now };
        var stored = await storage.PutAsync("support", id, attachment.AttachmentId, content, ct);
        attachment.ObjectKey=stored.ObjectKey; attachment.ChecksumSha256=stored.ChecksumSha256; attachment.Size=stored.Size;
        db.SupportAttachments.Add(attachment); await db.SaveChangesAsync(ct); if (tx is not null) await tx.CommitAsync(ct);
        return new(attachment.AttachmentId,fileName,mediaType);
    }
    public async Task<SupportAttachmentFile> DownloadAsync(Guid id, Guid attachmentId, Guid actor, CancellationToken ct)
    {
        var result = await db.SupportAttachments.AsNoTracking().Where(x => x.SupportRequestId == id && x.AttachmentId == attachmentId
            && (x.MessageId != null || x.UploadedByAccountId == actor)).SingleOrDefaultAsync(ct);
        if (result is null) throw new NotFoundException("Support image was not found.");
        return new(result.FileName,result.ContentType,await storage.ReadAsync("support",id,result.ObjectKey,result.ChecksumSha256,result.Size,ct));
    }
    public async Task<int> CleanupAttachmentsAsync(DateTimeOffset now, CancellationToken ct)
    {
        await using var tx=await db.Database.BeginTransactionAsync(ct);var cutoff=now.AddDays(-1);
        var expired=await db.SupportAttachments.FromSqlInterpolated($"SELECT * FROM support_attachments WHERE message_id IS NULL AND created_at < {cutoff} ORDER BY created_at LIMIT 500 FOR UPDATE SKIP LOCKED").ToArrayAsync(ct);
        db.SupportAttachments.RemoveRange(expired); await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);
        foreach(var file in expired) await storage.DeleteAsync("support",file.SupportRequestId,file.ObjectKey,ct);
        return expired.Length;
    }
}
