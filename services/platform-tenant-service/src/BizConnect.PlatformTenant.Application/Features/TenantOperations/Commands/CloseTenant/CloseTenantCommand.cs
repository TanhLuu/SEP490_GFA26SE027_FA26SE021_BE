using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantOperations.Commands.CloseTenant;
public sealed record CloseTenantCommand(Guid tenantId) : IRequest<TenantLifecycleResponse>;
