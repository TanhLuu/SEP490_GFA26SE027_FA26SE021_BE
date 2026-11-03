using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantSites.Commands.SaveTenantLanding;
public sealed record SaveTenantLandingCommand(Guid TenantId, UpdateLandingSettingsRequest Request) : IRequest<LandingSettingsView>;
