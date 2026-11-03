using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantSites.Queries.GetTenantSubdomain;
public sealed record GetTenantSubdomainQuery(Guid TenantId) : IRequest<TenantSubdomainView>;
