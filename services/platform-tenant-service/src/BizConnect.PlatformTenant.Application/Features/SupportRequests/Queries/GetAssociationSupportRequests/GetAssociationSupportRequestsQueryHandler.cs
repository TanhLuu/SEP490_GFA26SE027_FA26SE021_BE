using MediatR;
using BizConnect.PlatformTenant.Application.Features.AssociationRegistrations;

using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.TenantAccess;

namespace BizConnect.PlatformTenant.Application.Features.SupportRequests.Queries.GetAssociationSupportRequests;
public sealed class GetAssociationSupportRequestsQueryHandler(IAssociationSupportInbox inbox, ITenantAccessAuthorizer access, ICurrentAccount account) : IRequestHandler<GetAssociationSupportRequestsQuery, PagedResponse<SupportRequestListItemResponse>>
{
    public async Task<PagedResponse<SupportRequestListItemResponse>> Handle(GetAssociationSupportRequestsQuery message, CancellationToken ct)
    {
        Guid tenant = message.tenant;
        int page = message.page;
        int size = message.size;
        Actor(tenant);
        return await inbox.ListAsync(tenant, page, size, ct);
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
