using MediatR;

using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.TenantAccess;

namespace BizConnect.PlatformTenant.Application.Features.SupportRequests.Commands.UploadAssociationSupportAttachment;
public sealed class UploadAssociationSupportAttachmentCommandHandler(IAssociationSupportInbox inbox, ITenantAccessAuthorizer access, ICurrentAccount account, TimeProvider clock, SupportRequestsActions supportRequestsActions) : IRequestHandler<UploadAssociationSupportAttachmentCommand, SupportAttachmentView>
{
    public async Task<SupportAttachmentView> Handle(UploadAssociationSupportAttachmentCommand message, CancellationToken ct)
    {
        Guid tenant = message.tenant;
        Guid id = message.id;
        string name = message.name;
        string mediaType = message.mediaType;
        byte[] content = message.content;
        await GetAsync(tenant, id, ct);
        var actor = Actor(tenant, true);
        var file = SupportFiles.Normalize(new(name, mediaType, content));
        return await supportRequestsActions.UploadSupportAttachmentAsync(null, id, actor, false, file.FileName, file.ContentType, file.Content, clock.GetUtcNow(), ct);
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
