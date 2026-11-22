using BizConnect.Storage;
using MediatR;

using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.TenantAccess;

namespace BizConnect.PlatformTenant.Application.Features.TenantChangeRequests.Queries.DownloadTenantChangeAttachment;
public sealed class DownloadTenantChangeAttachmentQueryHandler(ITenantChangeRequestStore repository, ITenantAccessAuthorizer access, ICurrentAccount account, IPrivateFileStorage storage) : IRequestHandler<DownloadTenantChangeAttachmentQuery, TenantChangeAttachmentFile>
{
    public async Task<TenantChangeAttachmentFile> Handle(DownloadTenantChangeAttachmentQuery message, CancellationToken ct)
    {
        Guid? tenantId = message.tenantId;
        Guid requestId = message.requestId;
        Guid attachmentId = message.attachmentId;
        var request = await repository.FindAsync(requestId, ct) ?? throw new NotFoundException("Change request was not found.");
        if (tenantId is { } tenant)
        {
            Association(tenant, write: false);
            if (request.TenantId != tenant)
                throw new NotFoundException("Change request was not found.");
        }
        else
            Platform();
        var attachment = await repository.AttachmentAsync(requestId, attachmentId, ct) ?? throw new NotFoundException("Attachment was not found.");
        return new(attachment.FileName, attachment.ContentType, await storage.ReadAsync("tenant-change", requestId, attachment.ObjectKey, attachment.ChecksumSha256, attachment.Size, ct));
    }

    private void Association(Guid tenantId, bool write)
    {
        if (account.IsSuperAdmin)
            throw new ForbiddenException("Use the platform workspace.");
        access.EnsureTenantAccess(tenantId, write ? TenantPermissions.ProfileUpdate : TenantPermissions.ProfileRead);
    }

    private void Platform()
    {
        if (!account.IsSuperAdmin)
            throw new ForbiddenException("Super Admin is required.");
    }
}
