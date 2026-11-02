using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.AssociationRegistrations;
using BizConnect.PlatformTenant.Application.Features.TenantWorkspace;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AssociationSupport.Queries.AssociationSupportDownload;
public sealed class AssociationSupportDownloadQueryHandler(IAssociationSupportInbox inbox, ITenantAccessAuthorizer access, ICurrentAccount account, MediatR.ISender usecases) : IRequestHandler<AssociationSupportDownloadQuery, SupportAttachmentFile>
{
    public async Task<SupportAttachmentFile> Handle(AssociationSupportDownloadQuery message, CancellationToken token)
    {
        Guid tenant = message.tenant;
        Guid id = message.id;
        Guid attachment = message.attachment;
        CancellationToken ct = token;
        await GetAsync(tenant, id, ct);
        return await usecases.Send(new BizConnect.PlatformTenant.Application.Features.TenantSupportRequests.Queries.ReadSupportAttachment.ReadSupportAttachmentQuery(id, attachment, Actor(tenant)), ct);
    }

    private Guid Actor(Guid tenant, bool write = false)
    {
        if (account.IsSuperAdmin || !account.Roles.Contains("ASSOCIATION_ADMIN"))
            throw new ForbiddenException("Association Admin is required.");
        access.EnsureTenantAccess(tenant, write ? TenantPermissions.SupportCreate : TenantPermissions.SupportRead);
        return account.AccountId ?? throw new ForbiddenException("An authenticated administrator is required.");
    }

    private async Task<SupportRequestResponse> GetAsync(Guid tenant, Guid id, CancellationToken ct)
    {
        Actor(tenant);
        return await inbox.GetAsync(tenant, id, ct) ?? throw new NotFoundException("Support request was not found.");
    }
}
