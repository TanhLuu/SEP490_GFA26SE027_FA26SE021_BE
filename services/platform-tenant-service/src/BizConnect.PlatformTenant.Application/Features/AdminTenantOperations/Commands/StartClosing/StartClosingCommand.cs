using BizConnect.PlatformTenant.Application.Abstractions.Messaging;
using BizConnect.PlatformTenant.Application.Tenants;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AdminTenantOperations.Commands.StartClosing;

public sealed record StartClosingCommand(
    Guid TenantId,
    TenantLifecycleRequest Request) : ICommand<TenantLifecycleResponse>;
