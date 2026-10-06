using BizConnect.PlatformTenant.Application.PlatformCatalog;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AdminPlatformCatalog.Commands.CreateFeature;

public sealed class CreateFeatureCommandHandler(IPlatformCatalogService service)
    : IRequestHandler<CreateFeatureCommand, FeatureDefinitionResponse>
{
    public Task<FeatureDefinitionResponse> Handle(CreateFeatureCommand request, CancellationToken cancellationToken) =>
        service.CreateFeatureAsync(request.Request, cancellationToken);
}
