using MediatR;

using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.TenantAccess;

namespace BizConnect.PlatformTenant.Application.Features.TenantChangeRequests.Queries.GetTenantChangeRequest;
public sealed class GetTenantChangeRequestQueryHandler(ITenantChangeRequestStore repository, ITenantAccessAuthorizer access, ICurrentAccount account) : IRequestHandler<GetTenantChangeRequestQuery, TenantChangeRequestView>
{
    public async Task<TenantChangeRequestView> Handle(GetTenantChangeRequestQuery message, CancellationToken ct)
    {
        Guid? tenantId = message.tenantId;
        Guid requestId = message.requestId;
        if (tenantId is { } tenant)
            Association(tenant, write: false);
        else
            Platform();
        var request = await repository.FindAsync(requestId, ct) ?? throw new NotFoundException("Change request was not found.");
        if (tenantId is not null && request.TenantId != tenantId)
            throw new NotFoundException("Change request was not found.");
        var names = await repository.TenantNamesAsync([request.TenantId], ct);
        return new(request, await repository.CurrentAsync(request.TenantId, tenant => TenantChangeReadRules.Current(request.TenantId, tenant), ct), await repository.AttachmentsAsync(request, ct), names.GetValueOrDefault(request.TenantId));
    }

    private void Association(Guid tenantId, bool write)
    {
        if (account.IsSuperAdmin)
            throw new ForbiddenException("Use the platform workspace.");
        access.EnsureTenantAccess(tenantId, write ? TenantPermissions.ProfileUpdate : TenantPermissions.ProfileRead);
    }

    private void Platform()
    {
        if (!account.IsSuperAdmin)
            throw new ForbiddenException("Super Admin is required.");
    }
}
