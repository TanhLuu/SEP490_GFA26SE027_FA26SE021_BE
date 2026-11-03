using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.TenantWorkspace;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.SupportConversations.Queries.SupportConversationDownload;
public sealed class SupportConversationDownloadQueryHandler(MediatR.IMediator support, ITenantAccessAuthorizer access, ICurrentAccount account, MediatR.ISender usecases) : IRequestHandler<SupportConversationDownloadQuery, SupportAttachmentFile>
{
    public async Task<SupportAttachmentFile> Handle(SupportConversationDownloadQuery message, CancellationToken token)
    {
        Guid? tenant = message.tenant;
        Guid request = message.request;
        Guid attachment = message.attachment;
        CancellationToken ct = token;
        await AuthorizeAsync(tenant, request, false, ct);
        return await usecases.Send(new BizConnect.PlatformTenant.Application.Features.TenantSupportRequests.Queries.ReadSupportAttachment.ReadSupportAttachmentQuery(request, attachment, Actor), ct);
    }

    private Guid Actor => account.AccountId ?? throw new ForbiddenException("An authenticated account is required.");

    private async Task AuthorizeAsync(Guid? tenant, Guid request, bool write, CancellationToken ct)
    {
        if (tenant is { } id)
        {
            if (account.IsSuperAdmin)
                throw new ForbiddenException("Use the platform support workspace.");
            access.EnsureTenantAccess(id, write ? TenantPermissions.SupportCreate : TenantPermissions.SupportRead);
            await support.Send(new BizConnect.PlatformTenant.Application.Features.TenantSupportRequests.Queries.GetById.GetByIdQuery(id, request), ct);
        }
        else
        {
            if (!account.IsSuperAdmin)
                throw new ForbiddenException("Super Admin is required.");
            await support.Send(new BizConnect.PlatformTenant.Application.Features.AdminSupportRequests.Queries.GetById.GetByIdQuery(request), ct);
        }
    }
}
