using MediatR;

using BizConnect.PlatformTenant.Application.Features.TenantAccess;
using BizConnect.PlatformTenant.Application.Features.TenantOperations;

namespace BizConnect.PlatformTenant.Application.Features.TenantSites.Queries.GetTenantLanding;
public sealed class GetTenantLandingQueryHandler(ITenantSiteStore store, ITenantSiteSettings settings, ITenantAccessAuthorizer authorizer, TimeProvider clock, ITenantOperationalGate gate) : IRequestHandler<GetTenantLandingQuery, LandingSettingsView>
{
    public async Task<LandingSettingsView> Handle(GetTenantLandingQuery request, CancellationToken ct)
    {
        authorizer.EnsureTenantAccess(request.TenantId, TenantPermissions.BrandingRead);
        await gate.EnsureReadableAsync(request.TenantId, clock.GetUtcNow(), ct);
        return await store.GetLandingAsync(request.TenantId, ct) ?? settings.LandingDefaults;
    }
}
