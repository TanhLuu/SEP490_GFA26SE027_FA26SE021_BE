using BizConnect.PlatformTenant.Application.Abstractions.Messaging;
using BizConnect.PlatformTenant.Application.Tenants;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AdminTenantOperations.Commands.Close;

public sealed record CloseCommand(
    Guid TenantId,
    TenantLifecycleRequest Request) : ICommand<TenantLifecycleResponse>;
