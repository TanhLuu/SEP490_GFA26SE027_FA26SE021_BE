using MediatR;

using static BizConnect.PlatformTenant.Application.Features.TenantWorkspace.TenantWorkspaceRules;
using BizConnect.PlatformTenant.Application.Features.TenantOperations;
using BizConnect.PlatformTenant.Application.Features.Tenants;
using BizConnect.PlatformTenant.Application.Features.TenantAccess;

namespace BizConnect.PlatformTenant.Application.Features.TenantWorkspace.Queries.GetTenantBranding;
public sealed class GetTenantBrandingQueryHandler(ITenantWorkspaceStore repository, ITenantAccessAuthorizer accessAuthorizer, TimeProvider timeProvider, ITenantOperationalGate operationalGate) : IRequestHandler<GetTenantBrandingQuery, TenantBrandingResponse>
{
    public async Task<TenantBrandingResponse> Handle(GetTenantBrandingQuery message, CancellationToken cancellationToken)
    {
        Guid tenantId = message.TenantId;
        accessAuthorizer.EnsureTenantAccess(tenantId, TenantPermissions.BrandingRead);
        await operationalGate.EnsureReadableAsync(tenantId, timeProvider.GetUtcNow(), cancellationToken);
        var branding = WorkspacePersistenceRules.Required(await repository.ReadAsync(tenantId, false, cancellationToken), tenantId).Branding;
        return branding is null ? new(null, null, null, null, DateTimeOffset.MinValue) : MapBranding(branding);
    }
}
