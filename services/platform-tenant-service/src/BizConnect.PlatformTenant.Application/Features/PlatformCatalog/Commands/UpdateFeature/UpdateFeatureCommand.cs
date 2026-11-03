using BizConnect.PlatformTenant.Application.Abstractions.Messaging;

namespace BizConnect.PlatformTenant.Application.Features.PlatformCatalog.Commands.UpdateFeature;
public sealed record UpdateFeatureCommand(Guid FeatureId, UpdateFeatureDefinitionRequest Request) : ICommand<FeatureDefinitionResponse>;
