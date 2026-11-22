using BizConnect.PlatformTenant.Application.Abstractions.Messaging;

namespace BizConnect.PlatformTenant.Application.Features.PlatformCatalog.Commands.CreateFeature;
public sealed record CreateFeatureCommand(CreateFeatureDefinitionRequest Request) : ICommand<FeatureDefinitionResponse>;
