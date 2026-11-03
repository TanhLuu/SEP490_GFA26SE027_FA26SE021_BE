using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.TenantWorkspace;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.SupportConversations.Commands.SupportConversationUpload;
public sealed class SupportConversationUploadCommandHandler(MediatR.IMediator support, ITenantAccessAuthorizer access, ICurrentAccount account, TimeProvider clock, MediatR.ISender usecases) : IRequestHandler<SupportConversationUploadCommand, SupportAttachmentView>
{
    public async Task<SupportAttachmentView> Handle(SupportConversationUploadCommand message, CancellationToken token)
    {
        Guid? tenant = message.tenant;
        Guid request = message.request;
        string name = message.name;
        string mediaType = message.mediaType;
        byte[] content = message.content;
        CancellationToken ct = token;
        await AuthorizeAsync(tenant, request, true, ct);
        var file = SupportFiles.Normalize(new(name, mediaType, content));
        return await usecases.Send(new BizConnect.PlatformTenant.Application.Features.TenantSupportRequests.Commands.UploadSupportAttachment.UploadSupportAttachmentCommand(tenant, request, Actor, tenant is not null, file.FileName, file.ContentType, file.Content, clock.GetUtcNow()), ct);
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
