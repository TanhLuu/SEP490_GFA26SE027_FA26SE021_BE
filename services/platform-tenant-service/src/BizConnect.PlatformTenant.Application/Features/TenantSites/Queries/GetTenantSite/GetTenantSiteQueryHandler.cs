using BizConnect.Caching;
using MediatR;

using BizConnect.PlatformTenant.Application.Common;

namespace BizConnect.PlatformTenant.Application.Features.TenantSites.Queries.GetTenantSite;
public sealed class GetTenantSiteQueryHandler(ITenantSiteStore store, ITenantSiteSettings settings, IReadCache? cache = null) : IRequestHandler<GetTenantSiteQuery, TenantSiteView>
{
    public async Task<TenantSiteView> Handle(GetTenantSiteQuery request, CancellationToken ct)
    {
        // Same answer for unknown, reserved, malformed and inactive labels: no tenant enumeration.
        string? label;
        try
        {
            label = TenantSiteRules.Normalize(request.Subdomain, settings.ReservedSubdomains);
        }
        catch (ApplicationValidationException)
        {
            label = null;
        }

        var site = (label is null ? null : cache is null ? await store.FindActiveAsync(label, ct) : await cache.ReadAsync("platform", "tenant-sites", label, 30, token => store.FindActiveAsync(label, token), ct)) ?? throw new NotFoundException("Không tìm thấy cổng hiệp hội.");
        return site with
        {
            Landing = site.Landing ?? settings.LandingDefaults
        };
    }
}
