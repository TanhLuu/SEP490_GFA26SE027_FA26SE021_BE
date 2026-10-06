using BizConnect.PlatformTenant.Application.Tenants;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantFeatureSettings.Commands.Set;

public sealed class SetCommandHandler(ITenantOperationsService service)
    : IRequestHandler<SetCommand, EffectiveFeatureResponse>
{
    public Task<EffectiveFeatureResponse> Handle(SetCommand request, CancellationToken cancellationToken) =>
        service.SetFeaturePreferenceAsync(request.TenantId, request.FeatureCode, request.Request, cancellationToken);
}
