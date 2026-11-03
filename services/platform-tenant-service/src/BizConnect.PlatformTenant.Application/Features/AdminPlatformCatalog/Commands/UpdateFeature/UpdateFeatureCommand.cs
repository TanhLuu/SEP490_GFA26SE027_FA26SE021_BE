using BizConnect.PlatformTenant.Application.Abstractions.Messaging;
using BizConnect.PlatformTenant.Application.Features.PlatformCatalog;

namespace BizConnect.PlatformTenant.Application.Features.AdminPlatformCatalog.Commands.UpdateFeature;
public sealed record UpdateFeatureCommand(Guid FeatureId, UpdateFeatureDefinitionRequest Request) : ICommand<FeatureDefinitionResponse>;
