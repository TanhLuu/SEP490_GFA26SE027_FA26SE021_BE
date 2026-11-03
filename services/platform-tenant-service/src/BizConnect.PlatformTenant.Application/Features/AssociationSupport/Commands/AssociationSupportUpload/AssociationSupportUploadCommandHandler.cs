using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.AssociationRegistrations;
using BizConnect.PlatformTenant.Application.Features.TenantWorkspace;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AssociationSupport.Commands.AssociationSupportUpload;
public sealed class AssociationSupportUploadCommandHandler(IAssociationSupportInbox inbox, ITenantAccessAuthorizer access, ICurrentAccount account, TimeProvider clock, MediatR.ISender usecases) : IRequestHandler<AssociationSupportUploadCommand, SupportAttachmentView>
{
    public async Task<SupportAttachmentView> Handle(AssociationSupportUploadCommand message, CancellationToken token)
    {
        Guid tenant = message.tenant;
        Guid id = message.id;
        string name = message.name;
        string mediaType = message.mediaType;
        byte[] content = message.content;
        CancellationToken ct = token;
        await GetAsync(tenant, id, ct);
        var actor = Actor(tenant, true);
        var file = SupportFiles.Normalize(new(name, mediaType, content));
        return await usecases.Send(new BizConnect.PlatformTenant.Application.Features.TenantSupportRequests.Commands.UploadSupportAttachment.UploadSupportAttachmentCommand(null, id, actor, false, file.FileName, file.ContentType, file.Content, clock.GetUtcNow()), ct);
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
