using BizConnect.PlatformTenant.Application.Abstractions.Messaging;
using BizConnect.PlatformTenant.Application.Tenants;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AdminTenantOperations.Commands.ExpireFeatureOverride;

public sealed record ExpireFeatureOverrideCommand(
    Guid TenantId,
    Guid OverrideId) : ICommand<TenantFeatureOverrideResponse>;
