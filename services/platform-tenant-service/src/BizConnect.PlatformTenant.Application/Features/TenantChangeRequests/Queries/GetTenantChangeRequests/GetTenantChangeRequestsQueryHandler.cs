using MediatR;

using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.TenantAccess;

namespace BizConnect.PlatformTenant.Application.Features.TenantChangeRequests.Queries.GetTenantChangeRequests;
public sealed class GetTenantChangeRequestsQueryHandler(ITenantChangeRequestStore repository, ITenantAccessAuthorizer access, ICurrentAccount account) : IRequestHandler<GetTenantChangeRequestsQuery, IReadOnlyList<TenantChangeRequestView>>
{
    public async Task<IReadOnlyList<TenantChangeRequestView>> Handle(GetTenantChangeRequestsQuery message, CancellationToken ct)
    {
        Guid tenantId = message.tenantId;
        Association(tenantId, write: false);
        var current = await repository.CurrentAsync(tenantId, tenant => TenantChangeReadRules.Current(tenantId, tenant), ct);
        var views = new List<TenantChangeRequestView>();
        foreach (var request in (await repository.ListAsync(tenantId, null, ct)).Take(50))
            views.Add(new(request, current, await repository.AttachmentsAsync(request, ct)));
        return views;
    }

    private void Association(Guid tenantId, bool write)
    {
        if (account.IsSuperAdmin)
            throw new ForbiddenException("Use the platform workspace.");
        access.EnsureTenantAccess(tenantId, write ? TenantPermissions.ProfileUpdate : TenantPermissions.ProfileRead);
    }
}
