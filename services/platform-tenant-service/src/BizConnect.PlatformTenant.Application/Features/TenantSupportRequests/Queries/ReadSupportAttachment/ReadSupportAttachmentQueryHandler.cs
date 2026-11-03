using BizConnect.Storage;
using BizConnect.PlatformTenant.Domain.Exceptions;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantSupportRequests.Queries.ReadSupportAttachment;
public sealed class ReadSupportAttachmentQueryHandler(ISupportAttachmentStore files, IPrivateFileStorage storage) : IRequestHandler<ReadSupportAttachmentQuery, SupportAttachmentFile>
{
    public async Task<SupportAttachmentFile> Handle(ReadSupportAttachmentQuery r, CancellationToken ct)
    {
        var file = await files.FindAsync(r.RequestId, r.AttachmentId, r.Actor, ct) ?? throw new NotFoundException("Support image was not found.");
        return new(file.FileName, file.ContentType, await storage.ReadAsync("support", r.RequestId, file.ObjectKey, file.ChecksumSha256, file.Size, ct));
    }
}
