using BizConnect.PlatformTenant.Domain.Entities;
using System.Text.RegularExpressions;
using BizConnect.PlatformTenant.Application.Common;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantSites.Queries.GetTenantSubdomain;
public sealed class GetTenantSubdomainQueryHandler(ITenantSiteStore store, ITenantSiteSettings settings) : IRequestHandler<GetTenantSubdomainQuery, TenantSubdomainView>
{
    public async Task<TenantSubdomainView> Handle(GetTenantSubdomainQuery request, CancellationToken ct)
    {
        var view = await store.GetAsync(request.TenantId, ct) ?? throw new NotFoundException($"Tenant '{request.TenantId}' was not found.");
        if (!view.CanManageSubdomain || view.Subdomain is not null)
            return view;
        // A suggestion only; nothing changes until Super Admin saves it, so later short-name edits never move a live portal.
        foreach (var candidate in new[]
        {
            TenantSiteRules.Slug(view.ShortName),
            TenantSiteRules.Slug(view.TenantCode)
        }

        )
            if (candidate is not null && !settings.ReservedSubdomains.Contains(candidate) && !await store.IsTakenAsync(candidate, view.TenantId, ct))
                return view with
                {
                    SuggestedSubdomain = candidate
                };
        return view;
    }
}
