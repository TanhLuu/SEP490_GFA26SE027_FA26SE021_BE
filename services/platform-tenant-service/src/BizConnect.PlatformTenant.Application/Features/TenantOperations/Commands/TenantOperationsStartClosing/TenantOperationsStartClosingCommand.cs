using MediatR;
using BizConnect.PlatformTenant.Application.Common;

namespace BizConnect.PlatformTenant.Application.Features.TenantOperations.Commands.TenantOperationsStartClosing;
public sealed record TenantOperationsStartClosingCommand(Guid tenantId) : IRequest<TenantLifecycleResponse>;
