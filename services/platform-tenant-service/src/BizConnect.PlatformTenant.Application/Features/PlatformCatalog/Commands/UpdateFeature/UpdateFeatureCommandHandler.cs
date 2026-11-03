using MediatR;
using BizConnect.PlatformTenant.Domain.Rules;
using BizConnect.PlatformTenant.Domain.Enums;

using static BizConnect.PlatformTenant.Application.Features.PlatformCatalog.PlatformCatalogRules;
using BizConnect.PlatformTenant.Application.Common;

namespace BizConnect.PlatformTenant.Application.Features.PlatformCatalog.Commands.UpdateFeature;
public sealed class UpdateFeatureCommandHandler(ICatalogWriteStore writer, IFeatureCatalogStore featureStore) : IRequestHandler<UpdateFeatureCommand, FeatureDefinitionResponse>
{
    public async Task<FeatureDefinitionResponse> Handle(UpdateFeatureCommand message, CancellationToken cancellationToken)
    {
        Guid featureId = message.FeatureId;
        UpdateFeatureDefinitionRequest request = message.Request;
        var feature = await featureStore.GetFeatureForUpdateAsync(featureId, cancellationToken) ?? throw new NotFoundException($"FeatureDefinition '{featureId}' was not found.");
        if (ImplementedCatalog.Definition.Features.Any(f => f.Code == feature.Code && f.IsCore) && request.Status != CatalogStatus.ACTIVE)
            throw new ApplicationValidationException("Basic membership access cannot be deactivated. Configure its quota instead.");
        feature.UpdateMetadata(request.Name, request.Description, request.Status);
        await writer.SaveChangesAsync(cancellationToken);
        return MapFeature(feature);
    }
}
