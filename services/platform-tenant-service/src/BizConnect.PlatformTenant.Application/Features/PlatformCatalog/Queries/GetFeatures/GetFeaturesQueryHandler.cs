using MediatR;
using BizConnect.PlatformTenant.Domain.Enums;

using static BizConnect.PlatformTenant.Application.Features.PlatformCatalog.PlatformCatalogRules;

namespace BizConnect.PlatformTenant.Application.Features.PlatformCatalog.Queries.GetFeatures;
public sealed class GetFeaturesQueryHandler(IFeatureCatalogStore featureStore) : IRequestHandler<GetFeaturesQuery, IReadOnlyList<FeatureDefinitionResponse>>
{
    public async Task<IReadOnlyList<FeatureDefinitionResponse>> Handle(GetFeaturesQuery message, CancellationToken cancellationToken)
    {
        CatalogStatus? status = message.Status;
        EnsureDefinedStatus(status);
        var features = await featureStore.GetFeaturesAsync(status, cancellationToken);
        return features.OrderBy(feature => feature.Code).Select(MapFeature).ToArray();
    }
}
