using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.AssociationRegistrations;
using BizConnect.PlatformTenant.Application.Features.TenantWorkspace;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AssociationSupport.Queries.AssociationSupportMessages;
public sealed class AssociationSupportMessagesQueryHandler(IAssociationSupportInbox inbox, ISupportMessageStore conversation, ITenantAccessAuthorizer access, ICurrentAccount account) : IRequestHandler<AssociationSupportMessagesQuery, SupportMessagePage>
{
    public async Task<SupportMessagePage> Handle(AssociationSupportMessagesQuery message, CancellationToken token)
    {
        Guid tenant = message.tenant;
        Guid id = message.id;
        int page = message.page;
        int size = message.size;
        CancellationToken ct = token;
        await GetAsync(tenant, id, ct);
        if (page < 1 || page > 10000 || size < 1 || size > 50)
            throw new ApplicationValidationException("Invalid pagination.");
        return await conversation.MessagesAsync(id, page, size, ct);
    }

    private async Task<SupportRequestResponse> GetAsync(Guid tenant, Guid id, CancellationToken ct)
    {
        Actor(tenant);
        return await inbox.GetAsync(tenant, id, ct) ?? throw new NotFoundException("Support request was not found.");
    }

    private Guid Actor(Guid tenant, bool write = false)
    {
        if (account.IsSuperAdmin || !account.Roles.Contains("ASSOCIATION_ADMIN"))
            throw new ForbiddenException("Association Admin is required.");
        access.EnsureTenantAccess(tenant, write ? TenantPermissions.SupportCreate : TenantPermissions.SupportRead);
        return account.AccountId ?? throw new ForbiddenException("An authenticated administrator is required.");
    }
}
