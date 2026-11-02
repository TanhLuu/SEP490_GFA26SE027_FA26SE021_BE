using BizConnect.PlatformTenant.Domain.Entities;
using System.Text.RegularExpressions;
using BizConnect.PlatformTenant.Application.Common;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantSites.Queries.GetTenantLanding;
public sealed class GetTenantLandingQueryHandler(ITenantSiteStore store, ITenantSiteSettings settings, BizConnect.PlatformTenant.Application.Features.TenantAccess.ITenantAccessAuthorizer authorizer) : IRequestHandler<GetTenantLandingQuery, LandingSettingsView>
{
    public async Task<LandingSettingsView> Handle(GetTenantLandingQuery request, CancellationToken ct)
    {
        authorizer.EnsureTenantAccess(request.TenantId, BizConnect.PlatformTenant.Application.Features.TenantAccess.TenantPermissions.BrandingRead);
        return await store.GetLandingAsync(request.TenantId, ct) ?? settings.LandingDefaults;
    }
}
