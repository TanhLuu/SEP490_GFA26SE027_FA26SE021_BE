using BizConnect.PlatformTenant.Application.PlatformCatalog;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AdminPlatformCatalog.Commands.UpdateFeature;

public sealed class UpdateFeatureCommandHandler(IPlatformCatalogService service)
    : IRequestHandler<UpdateFeatureCommand, FeatureDefinitionResponse>
{
    public Task<FeatureDefinitionResponse> Handle(UpdateFeatureCommand request, CancellationToken cancellationToken) =>
        service.UpdateFeatureAsync(request.FeatureId, request.Request, cancellationToken);
}
