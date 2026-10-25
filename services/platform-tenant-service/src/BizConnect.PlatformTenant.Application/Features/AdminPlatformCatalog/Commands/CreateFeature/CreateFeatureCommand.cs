using BizConnect.PlatformTenant.Application.Abstractions.Messaging;
using BizConnect.PlatformTenant.Application.PlatformCatalog;

namespace BizConnect.PlatformTenant.Application.Features.AdminPlatformCatalog.Commands.CreateFeature;

public sealed record CreateFeatureCommand(
    CreateFeatureDefinitionRequest Request) : ICommand<FeatureDefinitionResponse>;
