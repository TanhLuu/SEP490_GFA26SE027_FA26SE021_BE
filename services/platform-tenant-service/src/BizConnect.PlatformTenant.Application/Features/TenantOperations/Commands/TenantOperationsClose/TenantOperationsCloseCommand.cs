using MediatR;
using BizConnect.PlatformTenant.Application.Common;

namespace BizConnect.PlatformTenant.Application.Features.TenantOperations.Commands.TenantOperationsClose;
public sealed record TenantOperationsCloseCommand(Guid tenantId) : IRequest<TenantLifecycleResponse>;
