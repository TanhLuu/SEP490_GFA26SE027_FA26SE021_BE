using BizConnect.Storage;
using BizConnect.PlatformTenant.Domain.Exceptions;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantSupportRequests.Commands.UploadSupportAttachment;
public sealed class UploadSupportAttachmentCommandHandler(ISupportWriteStore writes, ISupportAttachmentStore files, IPrivateFileStorage storage) : IRequestHandler<UploadSupportAttachmentCommand, SupportAttachmentView>
{
    public async Task<SupportAttachmentView> Handle(UploadSupportAttachmentCommand r, CancellationToken ct)
    {
        return await writes.InTransactionAsync(async () =>
        {
            var request = await writes.LockAsync(r.TenantId, r.RequestId, ct) ?? throw new NotFoundException("Support request was not found.");
            // Only the requester may add images to a resolved request (to reopen it with evidence).
            if (!r.Requester && request.Status == SupportRequestStatus.RESOLVED)
                throw new ConflictException("This request cannot receive files.");
            if (await files.PendingCountAsync(r.RequestId, r.Actor, ct) >= 6)
                throw new ApplicationValidationException("Too many pending images. Send the existing images first.");
            var attachment = new SupportAttachment
            {
                AttachmentId = Guid.NewGuid(),
                SupportRequestId = r.RequestId,
                UploadedByAccountId = r.Actor,
                FileName = r.FileName,
                ContentType = r.MediaType,
                CreatedAt = r.Now
            };
            var stored = await storage.PutAsync("support", r.RequestId, attachment.AttachmentId, r.Content, ct);
            attachment.ObjectKey = stored.ObjectKey;
            attachment.ChecksumSha256 = stored.ChecksumSha256;
            attachment.Size = stored.Size;
            writes.Add(attachment);
            await writes.SaveAsync(ct);
            return new SupportAttachmentView(attachment.AttachmentId, r.FileName, r.MediaType);
        }, ct);
    }
}
