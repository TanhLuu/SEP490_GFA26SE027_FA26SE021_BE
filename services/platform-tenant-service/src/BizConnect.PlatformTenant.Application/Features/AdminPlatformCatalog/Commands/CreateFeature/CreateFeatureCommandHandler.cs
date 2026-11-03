using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.AiAdministration;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Application.Features.PlatformCatalog;
using MediatR;
using static BizConnect.PlatformTenant.Application.Features.PlatformCatalog.PlatformCatalogRules;

namespace BizConnect.PlatformTenant.Application.Features.AdminPlatformCatalog.Commands.CreateFeature;
public sealed class CreateFeatureCommandHandler(ICatalogWriteStore writer, IFeatureCatalogStore featureStore) : IRequestHandler<CreateFeatureCommand, FeatureDefinitionResponse>
{
    public async Task<FeatureDefinitionResponse> Handle(CreateFeatureCommand message, CancellationToken token)
    {
        CreateFeatureDefinitionRequest request = message.Request;
        CancellationToken cancellationToken = token;
        if (!ImplementedCatalog.Definition.Features.Any(c => c.Code == request.Code))
            throw new ApplicationValidationException("Choose an implemented system capability.");
        var feature = FeatureDefinition.Create(request.Code, request.Name, request.Description, request.Status);
        if (await featureStore.FeatureCodeExistsAsync(feature.Code, cancellationToken))
        {
            throw new ConflictException($"Feature code '{feature.Code}' already exists.");
        }

        await writer.AddFeatureAsync(feature, cancellationToken);
        return MapFeature(feature);
    }
}
