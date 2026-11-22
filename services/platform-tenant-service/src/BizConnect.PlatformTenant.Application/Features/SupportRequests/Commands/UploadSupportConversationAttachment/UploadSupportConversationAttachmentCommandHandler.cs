using MediatR;

using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.TenantAccess;

namespace BizConnect.PlatformTenant.Application.Features.SupportRequests.Commands.UploadSupportConversationAttachment;
public sealed class UploadSupportConversationAttachmentCommandHandler(ITenantAccessAuthorizer access, ICurrentAccount account, TimeProvider clock, SupportRequestsActions supportRequestsActions) : IRequestHandler<UploadSupportConversationAttachmentCommand, SupportAttachmentView>
{
    public async Task<SupportAttachmentView> Handle(UploadSupportConversationAttachmentCommand message, CancellationToken ct)
    {
        Guid? tenant = message.tenant;
        Guid request = message.request;
        string name = message.name;
        string mediaType = message.mediaType;
        byte[] content = message.content;
        await AuthorizeAsync(tenant, request, true, ct);
        var file = SupportFiles.Normalize(new(name, mediaType, content));
        return await supportRequestsActions.UploadSupportAttachmentAsync(tenant, request, Actor, tenant is not null, file.FileName, file.ContentType, file.Content, clock.GetUtcNow(), ct);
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
