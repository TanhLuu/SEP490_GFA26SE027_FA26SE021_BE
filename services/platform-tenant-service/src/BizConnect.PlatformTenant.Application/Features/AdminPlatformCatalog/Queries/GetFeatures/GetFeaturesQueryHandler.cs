using BizConnect.PlatformTenant.Application.PlatformCatalog;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AdminPlatformCatalog.Queries.GetFeatures;

public sealed class GetFeaturesQueryHandler(IPlatformCatalogService service)
    : IRequestHandler<GetFeaturesQuery, IReadOnlyList<FeatureDefinitionResponse>>
{
    public Task<IReadOnlyList<FeatureDefinitionResponse>> Handle(GetFeaturesQuery request, CancellationToken cancellationToken) =>
        service.GetFeaturesAsync(request.Status, cancellationToken);
}
