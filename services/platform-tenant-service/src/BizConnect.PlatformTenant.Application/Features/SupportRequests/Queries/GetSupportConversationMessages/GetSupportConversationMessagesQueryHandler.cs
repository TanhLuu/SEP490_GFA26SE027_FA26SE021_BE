using MediatR;

using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.TenantAccess;

namespace BizConnect.PlatformTenant.Application.Features.SupportRequests.Queries.GetSupportConversationMessages;
public sealed class GetSupportConversationMessagesQueryHandler(ISupportMessageStore repository, ITenantAccessAuthorizer access, ICurrentAccount account, SupportRequestsActions supportRequestsActions) : IRequestHandler<GetSupportConversationMessagesQuery, SupportMessagePage>
{
    public async Task<SupportMessagePage> Handle(GetSupportConversationMessagesQuery message, CancellationToken ct)
    {
        Guid? tenant = message.tenant;
        Guid request = message.request;
        int page = message.page;
        int size = message.size;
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
