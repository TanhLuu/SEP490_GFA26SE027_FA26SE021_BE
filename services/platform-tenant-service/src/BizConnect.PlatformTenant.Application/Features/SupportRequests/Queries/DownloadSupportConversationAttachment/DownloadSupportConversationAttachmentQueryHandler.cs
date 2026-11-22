using MediatR;

using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.TenantAccess;

namespace BizConnect.PlatformTenant.Application.Features.SupportRequests.Queries.DownloadSupportConversationAttachment;
public sealed class DownloadSupportConversationAttachmentQueryHandler(ITenantAccessAuthorizer access, ICurrentAccount account, SupportRequestsActions supportRequestsActions) : IRequestHandler<DownloadSupportConversationAttachmentQuery, SupportAttachmentFile>
{
    public async Task<SupportAttachmentFile> Handle(DownloadSupportConversationAttachmentQuery message, CancellationToken ct)
    {
        Guid? tenant = message.tenant;
        Guid request = message.request;
        Guid attachment = message.attachment;
        await AuthorizeAsync(tenant, request, false, ct);
        return await supportRequestsActions.ReadSupportAttachmentAsync(request, attachment, Actor, ct);
    }

    private Guid Actor => account.AccountId ?? throw new ForbiddenException("An authenticated account is required.");

    private async Task AuthorizeAsync(Guid? tenant, Guid request, bool write, CancellationToken ct)
    {
        if (tenant is { } id)
        {
            if (account.IsSuperAdmin)
                throw new ForbiddenException("Use the platform support workspace.");
            access.EnsureTenantAccess(id, write ? TenantPermissions.SupportCreate : TenantPermissions.SupportRead);
            await supportRequestsActions.GetTenantSupportRequestAsync(id, request, ct);
        }
        else
        {
            if (!account.IsSuperAdmin)
                throw new ForbiddenException("Super Admin is required.");
            await supportRequestsActions.GetAdminSupportRequestAsync(request, ct);
        }
    }
}
