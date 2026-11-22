using MediatR;
using BizConnect.PlatformTenant.Domain.Rules;

using static BizConnect.PlatformTenant.Application.Features.PlatformCatalog.PlatformCatalogRules;
using BizConnect.PlatformTenant.Application.Common;

namespace BizConnect.PlatformTenant.Application.Features.PlatformCatalog.Commands.CreateFeature;
public sealed class CreateFeatureCommandHandler(ICatalogWriteStore writer, IFeatureCatalogStore featureStore) : IRequestHandler<CreateFeatureCommand, FeatureDefinitionResponse>
{
    public async Task<FeatureDefinitionResponse> Handle(CreateFeatureCommand message, CancellationToken cancellationToken)
    {
        CreateFeatureDefinitionRequest request = message.Request;
        if (!ImplementedCatalog.Definition.Features.Any(c => c.Code == request.Code))
            throw new ApplicationValidationException("Choose an implemented system capability.");
        var feature = FeatureDefinitionRules.Create(request.Code, request.Name, request.Description, request.Status);
        if (await featureStore.FeatureCodeExistsAsync(feature.Code, cancellationToken))
        {
            throw new ConflictException($"Feature code '{feature.Code}' already exists.");
        }

        await writer.AddFeatureAsync(feature, cancellationToken);
        return MapFeature(feature);
    }
}
