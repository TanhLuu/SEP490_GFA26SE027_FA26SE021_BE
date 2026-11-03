using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.AiAdministration;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Application.Features.PlatformCatalog;
using MediatR;
using static BizConnect.PlatformTenant.Application.Features.PlatformCatalog.PlatformCatalogRules;

namespace BizConnect.PlatformTenant.Application.Features.AdminPlatformCatalog.Queries.GetFeatures;
public sealed class GetFeaturesQueryHandler(IFeatureCatalogStore featureStore) : IRequestHandler<GetFeaturesQuery, IReadOnlyList<FeatureDefinitionResponse>>
{
    public async Task<IReadOnlyList<FeatureDefinitionResponse>> Handle(GetFeaturesQuery message, CancellationToken token)
    {
        CatalogStatus? status = message.Status;
        CancellationToken cancellationToken = token;
        EnsureDefinedStatus(status);
        var features = await featureStore.GetFeaturesAsync(status, cancellationToken);
        return features.OrderBy(feature => feature.Code).Select(MapFeature).ToArray();
    }
}
