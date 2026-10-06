using BizConnect.PlatformTenant.Application.Abstractions.Messaging;
using BizConnect.PlatformTenant.Application.Tenants;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AdminTenantOperations.Commands.Suspend;

public sealed record SuspendCommand(
    Guid TenantId,
    TenantLifecycleRequest Request) : ICommand<TenantLifecycleResponse>;
