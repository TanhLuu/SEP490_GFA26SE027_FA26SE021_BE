using BizConnect.PlatformTenant.Application.Abstractions.Messaging;
using BizConnect.PlatformTenant.Application.Tenants;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AdminTenantOperations.Commands.Reactivate;

public sealed record ReactivateCommand(
    Guid TenantId,
    TenantLifecycleRequest Request) : ICommand<TenantLifecycleResponse>;
