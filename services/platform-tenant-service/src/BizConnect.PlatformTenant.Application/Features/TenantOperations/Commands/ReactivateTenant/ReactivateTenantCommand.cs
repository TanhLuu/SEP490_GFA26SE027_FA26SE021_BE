using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantOperations.Commands.ReactivateTenant;
public sealed record ReactivateTenantCommand(Guid tenantId) : IRequest<TenantLifecycleResponse>;
