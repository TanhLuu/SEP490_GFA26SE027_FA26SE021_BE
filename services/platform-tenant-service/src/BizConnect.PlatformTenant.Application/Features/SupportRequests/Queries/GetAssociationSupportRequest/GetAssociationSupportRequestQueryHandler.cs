using MediatR;

using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.TenantAccess;

namespace BizConnect.PlatformTenant.Application.Features.SupportRequests.Queries.GetAssociationSupportRequest;
public sealed class GetAssociationSupportRequestQueryHandler(IAssociationSupportInbox inbox, ITenantAccessAuthorizer access, ICurrentAccount account) : IRequestHandler<GetAssociationSupportRequestQuery, SupportRequestResponse>
{
    public async Task<SupportRequestResponse> Handle(GetAssociationSupportRequestQuery message, CancellationToken ct)
    {
        Guid tenant = message.tenant;
        Guid id = message.id;
        Actor(tenant);
        var data = await inbox.GetAsync(tenant, id, ct) ?? throw new NotFoundException("Support request was not found.");
        return SupportRules.View(data);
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
