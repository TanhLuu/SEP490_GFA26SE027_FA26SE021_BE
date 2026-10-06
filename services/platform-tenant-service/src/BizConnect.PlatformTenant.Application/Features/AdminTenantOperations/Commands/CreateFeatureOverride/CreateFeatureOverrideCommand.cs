using BizConnect.PlatformTenant.Application.Abstractions.Messaging;
using BizConnect.PlatformTenant.Application.Tenants;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AdminTenantOperations.Commands.CreateFeatureOverride;

public sealed record CreateFeatureOverrideCommand(
    Guid TenantId,
    CreateFeatureOverrideRequest Request) : ICommand<TenantFeatureOverrideResponse>;
