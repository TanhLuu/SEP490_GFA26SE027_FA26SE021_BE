using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.TenantWorkspace;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.SupportConversations.Queries.SupportConversationMessages;
public sealed class SupportConversationMessagesQueryHandler(ISupportMessageStore repository, MediatR.IMediator support, ITenantAccessAuthorizer access, ICurrentAccount account) : IRequestHandler<SupportConversationMessagesQuery, SupportMessagePage>
{
    public async Task<SupportMessagePage> Handle(SupportConversationMessagesQuery message, CancellationToken token)
    {
        Guid? tenant = message.tenant;
        Guid request = message.request;
        int page = message.page;
        int size = message.size;
        CancellationToken ct = token;
        await AuthorizeAsync(tenant, request, false, ct);
        if (page is < 1 or > 10000 || size is < 1 or > 50)
            throw new ApplicationValidationException("Invalid message pagination.");
        return await repository.MessagesAsync(request, page, size, ct);
    }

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
