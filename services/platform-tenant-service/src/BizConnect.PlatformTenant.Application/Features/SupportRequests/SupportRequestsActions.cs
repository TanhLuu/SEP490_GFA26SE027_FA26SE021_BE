using BizConnect.Storage;

using BizConnect.PlatformTenant.Domain.Rules;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.TenantAccess;

namespace BizConnect.PlatformTenant.Application.Features.SupportRequests;
public sealed class SupportRequestsActions(ISupportWriteStore writes, ISupportMessageStore messages, ISupportAttachmentStore files, ISupportRequestStore reads, IPrivateFileStorage storage, ITenantAccessAuthorizer access, ICurrentAccount account)
{
    public async Task<SupportRequestResponse> ApplySupportActionAsync(Guid? tenantId, Guid requestId, Guid actor, string role, string action, SupportReplyInput input, DateTimeOffset now, CancellationToken ct)
    {
        return await writes.InTransactionAsync(async () =>
        {
            var request = await writes.LockAsync(tenantId, requestId, ct) ?? throw new NotFoundException("Support request was not found.");
            var ids = (input.AttachmentIds ?? []).Order().ToArray();
            // Resolving may come without a note; the thread then records a standard closing line.
            var body = (input.Body ?? "").Trim();
            if (body.Length == 0 && action == "RESOLVE") body = SupportRules.DefaultResolution;
            var hash = SupportRules.InputHash(role, action, body, ids);
            var existing = await messages.ExistingAsync(requestId, actor, input.ClientRequestId, ct);
            if (existing is not null)
            {
                if (existing.InputHash != hash)
                    throw new ConflictException("This reply key belongs to different content.");
                return SupportRules.View(request);
            }

            if (request.Version != input.Version)
                throw new ConflictException("Support request changed. Reload before replying.");
            var attachments = await files.PendingAsync(requestId, actor, ids, ct);
            if (attachments.Length != ids.Length)
                throw new ApplicationValidationException("Attachments must belong to this request and account.");
            try
            {
                var receiver = role == "SA" && request.RecipientTenantId is null || role == "AA" && request.RecipientTenantId is not null;
                switch (action)
                {
                    case "REPLY":
                        // Turns alternate: a side answers only after the other side has written.
                        var last = await messages.LastAuthorAsync(requestId, ct);
                        request.Reply(receiver, last is null ? null : last == (request.RecipientTenantId is null ? SupportAuthorRole.SA : SupportAuthorRole.AA));
                        break;
                    case "RESOLVE" when receiver:
                        request.Resolve(now, body);
                        break;
                    default:
                        throw new ApplicationValidationException("Unsupported support action.");
                }

                request.AdvanceVersion();
                var activity = SupportRules.Activity(request, actor, role, action, body, now, input.ClientRequestId, hash);
                writes.Add(activity.Message);
                writes.Add(activity.Notice);
                foreach (var attachment in attachments)
                    attachment.MessageId = activity.Message.MessageId;
                await writes.SaveAsync(ct);
                return SupportRules.View(request);
            }
            catch (DomainValidationException ex)
            {
                throw new ConflictException(ex.Message, ex);
            }
        }, ct);
    }

    public async Task<SupportRequestResponse> CreateSupportTicketAsync(Guid ownerId, Guid actor, CreateSupportRequest request, DateTimeOffset now, bool company, CancellationToken ct)
    {
        SupportRequest entity;
        if (company)
            entity = SupportRequestRules.CreateForCompany(ownerId, actor, request.Subject, request.Description, now, request.RecipientTenantId);
        else
        {
            var tenant = await reads.TenantAsync(ownerId, ct) ?? throw new NotFoundException("Association was not found.");
            if (tenant.Status is not (TenantStatus.ACTIVE or TenantStatus.SUSPENDED))
                throw new ConflictException("Association support is not available in this status.");
            if (request.RecipientTenantId is not null)
                throw new ApplicationValidationException("Association requests are sent to BizConnect.");
            entity = SupportRequestRules.Create(ownerId, actor, request.Subject, request.Description, now);
        }

        writes.Add(entity);
        var files = SupportFiles.NormalizeMany(request.Files);
        var activity = SupportRules.Activity(entity, actor, company ? "BUSINESS" : "AA", "CREATED", company ? "Doanh nghiệp đã gửi yêu cầu hỗ trợ." : "Hiệp hội đã gửi yêu cầu hỗ trợ.", now);
        writes.Add(activity.Message);
        writes.Add(activity.Notice);
        foreach (var file in files)
        {
            var id = Guid.NewGuid();
            var stored = await storage.PutAsync("support", entity.SupportRequestId, id, file.Content, ct);
            writes.Add(new SupportAttachment { AttachmentId = id, SupportRequestId = entity.SupportRequestId, MessageId = activity.Message.MessageId, UploadedByAccountId = actor, FileName = file.FileName, ContentType = file.ContentType, ObjectKey = stored.ObjectKey, ChecksumSha256 = stored.ChecksumSha256, Size = stored.Size, CreatedAt = now });
        }

        await writes.SaveAsync(ct);
        var view = SupportRules.View(entity);
        return company ? view with
        {
            RecipientName = entity.RecipientTenantId is { } recipient ? await reads.RecipientNameAsync(recipient, ct) : null
        }

        : view;
    }

    public async Task<SupportAttachmentView> UploadSupportAttachmentAsync(Guid? tenantId, Guid requestId, Guid actor, bool requester, string fileName, string mediaType, byte[] content, DateTimeOffset now, CancellationToken ct)
    {
        return await writes.InTransactionAsync(async () =>
        {
            var request = await writes.LockAsync(tenantId, requestId, ct) ?? throw new NotFoundException("Support request was not found.");
            // A resolved request is closed for good: no more files from either side.
            if (request.Status == SupportRequestStatus.RESOLVED)
                throw new ConflictException("This request cannot receive files.");
            if (await files.PendingCountAsync(requestId, actor, ct) >= 6)
                throw new ApplicationValidationException("Too many pending images. Send the existing images first.");
            var attachment = new SupportAttachment
            {
                AttachmentId = Guid.NewGuid(),
                SupportRequestId = requestId,
                UploadedByAccountId = actor,
                FileName = fileName,
                ContentType = mediaType,
                CreatedAt = now
            };
            var stored = await storage.PutAsync("support", requestId, attachment.AttachmentId, content, ct);
            attachment.ObjectKey = stored.ObjectKey;
            attachment.ChecksumSha256 = stored.ChecksumSha256;
            attachment.Size = stored.Size;
            writes.Add(attachment);
            await writes.SaveAsync(ct);
            return new SupportAttachmentView(attachment.AttachmentId, fileName, mediaType);
        }, ct);
    }

    public async Task<SupportAttachmentFile> ReadSupportAttachmentAsync(Guid requestId, Guid attachmentId, Guid actor, CancellationToken ct)
    {
        var file = await files.FindAsync(requestId, attachmentId, actor, ct) ?? throw new NotFoundException("Support image was not found.");
        return new(file.FileName, file.ContentType, await storage.ReadAsync("support", requestId, file.ObjectKey, file.ChecksumSha256, file.Size, ct));
    }

    public async Task<SupportRequestData> GetTenantSupportRequestAsync(Guid tenantId, Guid requestId, CancellationToken ct)
    {
        Guid id = requestId;
        access.EnsureTenantAccess(tenantId, TenantPermissions.SupportRead);
        return await reads.GetTenantRequestAsync(tenantId, id, ct) ?? throw new NotFoundException("Support request was not found.");
    }

    public async Task<SupportRequestData> GetAdminSupportRequestAsync(Guid requestId, CancellationToken ct)
    {
        Guid id = requestId;
        if (!account.IsSuperAdmin)
            throw new ForbiddenException("Super Admin is required.");
        return await reads.GetByIdAsync(id, ct) ?? throw new NotFoundException("Support request was not found.");
    }
}
