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

public sealed class SupportConversationRepository(PlatformTenantDbContext db) : ISupportConversationRepository
{
    public const string NoticeEvent = "platform.support.notification.v1";
    internal static void AddActivity(PlatformTenantDbContext db, SupportRequest request, Guid? actor, string role,
        string kind, string body, DateTimeOffset now, Guid? clientId = null, string? hash = null)
    {
        var message = new SupportMessage { MessageId = Guid.NewGuid(), SupportRequestId = request.SupportRequestId,
            AuthorAccountId = actor, AuthorRole = role, Kind = kind, Body = body, CreatedAt = now, ClientRequestId = clientId, InputHash = hash };
        db.SupportMessages.Add(message);
        db.OutboxMessages.Add(OutboxMessage.Create(message.MessageId, NoticeEvent, "SupportRequest", request.SupportRequestId, 1,
            JsonSerializer.Serialize(new { request.TenantId, RequestId = request.SupportRequestId, MessageId = message.MessageId,
                // Side to notify: the platform for requester activity, otherwise the requester side.
                Side = request.RecipientTenantId is not null ? (role == "BUSINESS" ? "AA_RECEIVER" : "BUSINESS") : (role is "AA" or "BUSINESS" ? "SA" : "AA"),
                request.RecipientTenantId, CompanyId = request.RequesterCompanyId, request.RequesterAccountId }), now));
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
    public async Task<SupportRequestResponse> StartAsync(Guid requestId, Guid actorId, DateTimeOffset now, CancellationToken ct)
    {
        await using var tx = db.Database.CurrentTransaction is null ? await db.Database.BeginTransactionAsync(ct) : null;
        var request = await LockedAsync(null, requestId, ct);
        if (request.RecipientTenantId is not null) throw new NotFoundException("Support request was not found.");
        try
        {
            if (request.Start()) { request.AdvanceVersion(); AddActivity(db, request, actorId, "SA", "STARTED", "Quản trị nền tảng đã tiếp nhận yêu cầu.", now); }
            await db.SaveChangesAsync(ct); if (tx is not null) await tx.CommitAsync(ct); return SupportRepository.Map(request);
        }
        catch (DomainValidationException ex) { throw new ConflictException(ex.Message, ex); }
    }
    public async Task<SupportRequestResponse> CancelAsync(Guid? tenantId, Guid requestId, Guid actorId, string role, DateTimeOffset now, CancellationToken ct)
    {
        await using var tx = db.Database.CurrentTransaction is null ? await db.Database.BeginTransactionAsync(ct) : null;
        var request = await LockedAsync(tenantId, requestId, ct);
        try
        {
            if (request.Cancel()) { request.AdvanceVersion(); AddActivity(db, request, actorId, role, "CANCELLED", role == "BUSINESS" ? "Doanh nghiệp đã hủy yêu cầu." : "Hiệp hội đã hủy yêu cầu.", now); }
            await db.SaveChangesAsync(ct); if (tx is not null) await tx.CommitAsync(ct); return SupportRepository.Map(request);
        }
        catch (DomainValidationException ex) { throw new ConflictException(ex.Message, ex); }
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
                case "START" when receiver: request.Start(); break;
                case "REPLY": request.Reply(receiver); break;
                case "REQUEST_INFO" when receiver: request.WaitForReply(); break;
                case "RESOLVE" when receiver: request.Resolve(now, body); break;
                case "REOPEN" when !receiver && role is "AA" or "BUSINESS": request.Reopen(now); break;
                case "CONFIRM" when !receiver && role is "AA" or "BUSINESS": request.Close(now, actor); break;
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
        return new(messages.Select(x => new SupportMessageView(x.MessageId, x.AuthorAccountId, x.AuthorRole, x.Kind, x.Body, x.CreatedAt,
            attachments.Where(a => a.MessageId == x.MessageId).Select(a => new SupportAttachmentView(a.AttachmentId,a.FileName,a.ContentType)).ToArray())).ToArray(), page, size, total);
    }
    public async Task<SupportAttachmentView> UploadAsync(Guid? tenant, Guid id, Guid actor, bool requester, string fileName, string mediaType, byte[] content, DateTimeOffset now, CancellationToken ct)
    {
        await using var tx = db.Database.CurrentTransaction is null ? await db.Database.BeginTransactionAsync(ct) : null;
        var request = await LockedAsync(tenant, id, ct);
        // Only the requester may add images to a resolved request (to reopen it with evidence).
        if (request.Status is SupportRequestStatus.CLOSED or SupportRequestStatus.CANCELLED || (!requester && request.Status == SupportRequestStatus.RESOLVED)) throw new ConflictException("This request cannot receive files.");
        if (await db.SupportAttachments.CountAsync(x => x.SupportRequestId == id && x.UploadedByAccountId == actor && x.MessageId == null, ct) >= 6)
            throw new ApplicationValidationException("Too many pending images. Send the existing images first.");
        var attachment = new SupportAttachment { AttachmentId = Guid.NewGuid(), SupportRequestId = id, UploadedByAccountId = actor,
            FileName = fileName, ContentType = mediaType, Content = content, CreatedAt = now };
        db.SupportAttachments.Add(attachment); await db.SaveChangesAsync(ct); if (tx is not null) await tx.CommitAsync(ct);
        return new(attachment.AttachmentId,fileName,mediaType);
    }
    public async Task<SupportAttachmentFile> DownloadAsync(Guid id, Guid attachmentId, Guid actor, CancellationToken ct)
    {
        var result = await db.SupportAttachments.AsNoTracking().Where(x => x.SupportRequestId == id && x.AttachmentId == attachmentId
            && (x.MessageId != null || x.UploadedByAccountId == actor)).Select(x => new SupportAttachmentFile(x.FileName,x.ContentType,x.Content)).SingleOrDefaultAsync(ct);
        return result ?? throw new NotFoundException("Support image was not found.");
    }
    public async Task<int> MaintainAsync(DateTimeOffset now, CancellationToken ct)
    {
        var due = await db.SupportRequests.AsNoTracking().Where(x => x.Status == SupportRequestStatus.RESOLVED && x.ResolvedAt != null
            && (x.AutoCloseAt <= now || (x.ReminderSentAt == null && x.ResolvedAt <= now.AddDays(-5))))
            .OrderBy(x => x.ResolvedAt).Select(x => x.SupportRequestId).Take(100).ToArrayAsync(ct);
        var changed = 0;
        foreach (var id in due)
        {
            await using var tx = db.Database.CurrentTransaction is null ? await db.Database.BeginTransactionAsync(ct) : null;
            var request = await LockedAsync(null, id, ct);
            if (request.Status != SupportRequestStatus.RESOLVED) continue;
            if (request.AutoCloseAt is { } end && end <= now)
            {
                request.Close(now, null, true); request.AdvanceVersion();
                AddActivity(db, request, null, "SYSTEM", "AUTO_CLOSED", "Hệ thống tự đóng do không nhận được phản hồi trong 7 ngày sau khi giải quyết.", now); changed++;
            }
            else if (request.Remind(now))
            {
                request.AdvanceVersion(); AddActivity(db, request, null, "SYSTEM", "REMINDER", "Yêu cầu đã được giải quyết 5 ngày. Vui lòng xác nhận hoặc báo còn vấn đề trước khi hệ thống tự đóng ở ngày thứ 7.", now); changed++;
            }
            await db.SaveChangesAsync(ct); if (tx is not null) await tx.CommitAsync(ct);
        }
        await db.SupportAttachments.Where(x => x.MessageId == null && x.CreatedAt < now.AddDays(-1)).ExecuteDeleteAsync(ct);
        return changed;
    }
}
