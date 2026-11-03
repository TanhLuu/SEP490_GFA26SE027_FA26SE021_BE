using BizConnect.PlatformTenant.Application.Abstractions.Messaging;
using BizConnect.PlatformTenant.Application.Features.IntegrationEvents;

namespace BizConnect.PlatformTenant.Application.Features.TenantProvisioning.Commands.CompleteTenantProvisioning;
public sealed record CompleteTenantProvisioningCommand(Guid TenantId) : ICommand<TenantActivationResult>;
