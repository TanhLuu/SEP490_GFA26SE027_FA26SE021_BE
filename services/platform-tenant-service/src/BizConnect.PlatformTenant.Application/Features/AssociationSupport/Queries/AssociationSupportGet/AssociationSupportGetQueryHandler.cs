using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.AssociationRegistrations;
using BizConnect.PlatformTenant.Application.Features.TenantWorkspace;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AssociationSupport.Queries.AssociationSupportGet;
public sealed class AssociationSupportGetQueryHandler(IAssociationSupportInbox inbox, ITenantAccessAuthorizer access, ICurrentAccount account) : IRequestHandler<AssociationSupportGetQuery, SupportRequestResponse>
{
    public async Task<SupportRequestResponse> Handle(AssociationSupportGetQuery message, CancellationToken token)
    {
        Guid tenant = message.tenant;
        Guid id = message.id;
        CancellationToken ct = token;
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
