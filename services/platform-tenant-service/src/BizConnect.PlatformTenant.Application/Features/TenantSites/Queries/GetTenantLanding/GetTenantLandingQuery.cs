using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantSites.Queries.GetTenantLanding;
public sealed record GetTenantLandingQuery(Guid TenantId) : IRequest<LandingSettingsView>;
