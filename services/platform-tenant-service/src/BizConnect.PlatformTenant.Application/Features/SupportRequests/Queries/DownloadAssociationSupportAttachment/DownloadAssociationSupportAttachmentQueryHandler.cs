using MediatR;

using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.TenantAccess;

namespace BizConnect.PlatformTenant.Application.Features.SupportRequests.Queries.DownloadAssociationSupportAttachment;
public sealed class DownloadAssociationSupportAttachmentQueryHandler(IAssociationSupportInbox inbox, ITenantAccessAuthorizer access, ICurrentAccount account, SupportRequestsActions supportRequestsActions) : IRequestHandler<DownloadAssociationSupportAttachmentQuery, SupportAttachmentFile>
{
    public async Task<SupportAttachmentFile> Handle(DownloadAssociationSupportAttachmentQuery message, CancellationToken ct)
    {
        Guid tenant = message.tenant;
        Guid id = message.id;
        Guid attachment = message.attachment;
        await GetAsync(tenant, id, ct);
        return await supportRequestsActions.ReadSupportAttachmentAsync(id, attachment, Actor(tenant), ct);
    }

    private Guid Actor(Guid tenant, bool write = false)
    {
        // The association answers through its admin or staff granted the support permission (checked next).
        if (account.IsSuperAdmin)
            throw new ForbiddenException("Use the platform support workspace.");
        access.EnsureTenantAccess(tenant, write ? TenantPermissions.SupportCreate : TenantPermissions.SupportRead);
        return account.AccountId ?? throw new ForbiddenException("An authenticated administrator is required.");
    }

    private async Task<SupportRequestData> GetAsync(Guid tenant, Guid id, CancellationToken ct)
    {
        Actor(tenant);
        return await inbox.GetAsync(tenant, id, ct) ?? throw new NotFoundException("Support request was not found.");
    }
}
