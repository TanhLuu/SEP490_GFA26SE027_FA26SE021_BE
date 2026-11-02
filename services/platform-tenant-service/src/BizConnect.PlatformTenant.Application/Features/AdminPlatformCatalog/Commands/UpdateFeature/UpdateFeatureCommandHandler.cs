using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.AiAdministration;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Application.Features.PlatformCatalog;
using MediatR;
using static BizConnect.PlatformTenant.Application.Features.PlatformCatalog.PlatformCatalogRules;

namespace BizConnect.PlatformTenant.Application.Features.AdminPlatformCatalog.Commands.UpdateFeature;
public sealed class UpdateFeatureCommandHandler(ICatalogWriteStore writer, IFeatureCatalogStore featureStore) : IRequestHandler<UpdateFeatureCommand, FeatureDefinitionResponse>
{
    public async Task<FeatureDefinitionResponse> Handle(UpdateFeatureCommand message, CancellationToken token)
    {
        Guid featureId = message.FeatureId;
        UpdateFeatureDefinitionRequest request = message.Request;
        CancellationToken cancellationToken = token;
        var feature = await featureStore.GetFeatureForUpdateAsync(featureId, cancellationToken) ?? throw new NotFoundException($"FeatureDefinition '{featureId}' was not found.");
        if (ImplementedCatalog.Definition.Features.Any(f => f.Code == feature.Code && f.IsCore) && request.Status != CatalogStatus.ACTIVE)
            throw new ApplicationValidationException("Basic membership access cannot be deactivated. Configure its quota instead.");
        feature.UpdateMetadata(request.Name, request.Description, request.Status);
        await writer.SaveChangesAsync(cancellationToken);
        return MapFeature(feature);
    }
}
