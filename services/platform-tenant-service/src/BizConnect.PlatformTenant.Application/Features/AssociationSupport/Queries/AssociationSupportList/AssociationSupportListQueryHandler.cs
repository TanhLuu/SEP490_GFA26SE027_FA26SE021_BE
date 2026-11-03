using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.AssociationRegistrations;
using BizConnect.PlatformTenant.Application.Features.TenantWorkspace;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AssociationSupport.Queries.AssociationSupportList;
public sealed class AssociationSupportListQueryHandler(IAssociationSupportInbox inbox, ITenantAccessAuthorizer access, ICurrentAccount account) : IRequestHandler<AssociationSupportListQuery, PagedResponse<SupportRequestListItemResponse>>
{
    public Task<PagedResponse<SupportRequestListItemResponse>> Handle(AssociationSupportListQuery message, CancellationToken token)
    {
        Guid tenant = message.tenant;
        int page = message.page;
        int size = message.size;
        CancellationToken ct = token;
        Actor(tenant);
        return inbox.ListAsync(tenant, page, size, ct);
    }

    private Guid Actor(Guid tenant, bool write = false)
    {
        if (account.IsSuperAdmin || !account.Roles.Contains("ASSOCIATION_ADMIN"))
            throw new ForbiddenException("Association Admin is required.");
        access.EnsureTenantAccess(tenant, write ? TenantPermissions.SupportCreate : TenantPermissions.SupportRead);
        return account.AccountId ?? throw new ForbiddenException("An authenticated administrator is required.");
    }
}
