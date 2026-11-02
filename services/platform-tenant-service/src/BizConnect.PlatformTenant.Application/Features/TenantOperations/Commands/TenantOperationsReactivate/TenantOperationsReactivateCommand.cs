using MediatR;
using BizConnect.PlatformTenant.Application.Common;

namespace BizConnect.PlatformTenant.Application.Features.TenantOperations.Commands.TenantOperationsReactivate;
public sealed record TenantOperationsReactivateCommand(Guid tenantId) : IRequest<TenantLifecycleResponse>;
