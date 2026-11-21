using MediatR;

using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.TenantAccess;

namespace BizConnect.PlatformTenant.Application.Features.SupportRequests.Queries.GetAssociationSupportMessages;
public sealed class GetAssociationSupportMessagesQueryHandler(IAssociationSupportInbox inbox, ISupportMessageStore conversation, ITenantAccessAuthorizer access, ICurrentAccount account) : IRequestHandler<GetAssociationSupportMessagesQuery, SupportMessagePage>
{
    public async Task<SupportMessagePage> Handle(GetAssociationSupportMessagesQuery message, CancellationToken ct)
    {
        Guid tenant = message.tenant;
        Guid id = message.id;
        int page = message.page;
        int size = message.size;
        await GetAsync(tenant, id, ct);
        if (page < 1 || page > 10000 || size < 1 || size > 50)
            throw new ApplicationValidationException("Invalid pagination.");
        return await conversation.MessagesAsync(id, page, size, ct);
    }

    private async Task<SupportRequestData> GetAsync(Guid tenant, Guid id, CancellationToken ct)
    {
        Actor(tenant);
        return await inbox.GetAsync(tenant, id, ct) ?? throw new NotFoundException("Support request was not found.");
    }

    private Guid Actor(Guid tenant, bool write = false)
    {
        // The association answers through its admin or staff granted the support permission (checked next).
        if (account.IsSuperAdmin)
            throw new ForbiddenException("Use the platform support workspace.");
        access.EnsureTenantAccess(tenant, write ? TenantPermissions.SupportCreate : TenantPermissions.SupportRead);
        return account.AccountId ?? throw new ForbiddenException("An authenticated administrator is required.");
    }
}
