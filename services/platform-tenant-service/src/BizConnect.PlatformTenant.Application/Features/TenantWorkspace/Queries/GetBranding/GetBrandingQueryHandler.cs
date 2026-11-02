using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Application.Features.TenantWorkspace;
using MediatR;
using static BizConnect.PlatformTenant.Application.Features.TenantWorkspace.TenantWorkspaceRules;

namespace BizConnect.PlatformTenant.Application.Features.TenantWorkspace.Queries.GetBranding;
public sealed class GetBrandingQueryHandler(ITenantWorkspaceStore repository, ITenantAccessAuthorizer accessAuthorizer, TimeProvider timeProvider, ITenantOperationalGate operationalGate) : IRequestHandler<GetBrandingQuery, TenantBrandingResponse>
{
    public async Task<TenantBrandingResponse> Handle(GetBrandingQuery message, CancellationToken token)
    {
        Guid tenantId = message.TenantId;
        CancellationToken cancellationToken = token;
        accessAuthorizer.EnsureTenantAccess(tenantId, TenantPermissions.BrandingRead);
        await operationalGate.EnsureAsync(tenantId, timeProvider.GetUtcNow(), cancellationToken);
        var branding = WorkspacePersistenceRules.Required(await repository.ReadAsync(tenantId, false, cancellationToken), tenantId).Branding;
        return branding is null ? new(null, null, null, null, DateTimeOffset.MinValue) : MapBranding(branding);
    }
}
