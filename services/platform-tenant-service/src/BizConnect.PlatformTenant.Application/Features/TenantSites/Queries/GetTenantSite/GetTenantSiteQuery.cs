using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantSites.Queries.GetTenantSite;
public sealed record GetTenantSiteQuery(string Subdomain) : IRequest<TenantSiteView>;
