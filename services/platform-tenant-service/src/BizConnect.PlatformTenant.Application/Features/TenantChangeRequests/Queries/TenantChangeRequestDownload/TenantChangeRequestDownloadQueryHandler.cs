using BizConnect.Storage;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Domain.Common;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using static BizConnect.PlatformTenant.Application.Features.TenantChangeRequests.TenantChangeStatuses;
using static BizConnect.PlatformTenant.Domain.Enums.TenantChangeRequestStatus;
using static BizConnect.PlatformTenant.Application.Features.TenantChangeRequests.TenantChangeRequestRules;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantChangeRequests.Queries.TenantChangeRequestDownload;
public sealed class TenantChangeRequestDownloadQueryHandler(ITenantChangeRequestStore repository, ITenantAccessAuthorizer access, ICurrentAccount account, IPrivateFileStorage storage) : IRequestHandler<TenantChangeRequestDownloadQuery, TenantChangeAttachmentFile>
{
    public async Task<TenantChangeAttachmentFile> Handle(TenantChangeRequestDownloadQuery message, CancellationToken token)
    {
        Guid? tenantId = message.tenantId;
        Guid requestId = message.requestId;
        Guid attachmentId = message.attachmentId;
        CancellationToken ct = token;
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
