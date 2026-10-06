using BizConnect.PlatformTenant.Application.Abstractions.Messaging;
using BizConnect.PlatformTenant.Application.Integration;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AdminTenants.Commands.CompleteProvisioning;

public sealed record CompleteProvisioningCommand(
    Guid TenantId) : ICommand<TenantActivationResult>;
