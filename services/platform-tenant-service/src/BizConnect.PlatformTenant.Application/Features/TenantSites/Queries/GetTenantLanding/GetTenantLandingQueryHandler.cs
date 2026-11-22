using MediatR;

using BizConnect.PlatformTenant.Application.Features.TenantAccess;

namespace BizConnect.PlatformTenant.Application.Features.TenantSites.Queries.GetTenantLanding;
public sealed class GetTenantLandingQueryHandler(ITenantSiteStore store, ITenantSiteSettings settings, ITenantAccessAuthorizer authorizer) : IRequestHandler<GetTenantLandingQuery, LandingSettingsView>
{
    public async Task<LandingSettingsView> Handle(GetTenantLandingQuery request, CancellationToken ct)
    {
        authorizer.EnsureTenantAccess(request.TenantId, TenantPermissions.BrandingRead);
        return await store.GetLandingAsync(request.TenantId, ct) ?? settings.LandingDefaults;
    }
}
