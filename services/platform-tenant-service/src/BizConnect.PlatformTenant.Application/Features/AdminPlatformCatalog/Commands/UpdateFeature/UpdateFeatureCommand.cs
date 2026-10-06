using BizConnect.PlatformTenant.Application.Abstractions.Messaging;
using BizConnect.PlatformTenant.Application.PlatformCatalog;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AdminPlatformCatalog.Commands.UpdateFeature;

public sealed record UpdateFeatureCommand(
    Guid FeatureId,
    UpdateFeatureDefinitionRequest Request) : ICommand<FeatureDefinitionResponse>;
