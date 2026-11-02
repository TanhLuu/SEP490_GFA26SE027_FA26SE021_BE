using BizConnect.Storage;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Domain.Common;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using static BizConnect.PlatformTenant.Application.Features.TenantChangeRequests.TenantChangeStatuses;
using static BizConnect.PlatformTenant.Domain.Enums.TenantChangeRequestStatus;
using static BizConnect.PlatformTenant.Application.Features.TenantChangeRequests.TenantChangeRequestRules;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantChangeRequests.Queries.TenantChangeRequestGet;
public sealed class TenantChangeRequestGetQueryHandler(ITenantChangeRequestStore repository, ITenantAccessAuthorizer access, ICurrentAccount account) : IRequestHandler<TenantChangeRequestGetQuery, TenantChangeRequestView>
{
    public async Task<TenantChangeRequestView> Handle(TenantChangeRequestGetQuery message, CancellationToken token)
    {
        Guid? tenantId = message.tenantId;
        Guid requestId = message.requestId;
        CancellationToken ct = token;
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
