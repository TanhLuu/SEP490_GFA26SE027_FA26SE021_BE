using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantOperations.Commands.StartTenantClosing;
public sealed record StartTenantClosingCommand(Guid tenantId) : IRequest<TenantLifecycleResponse>;
