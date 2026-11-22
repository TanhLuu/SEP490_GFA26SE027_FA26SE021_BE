using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantOperations.Commands.ChangeTenantSuspension;
public sealed record ChangeTenantSuspensionCommand(Guid tenantId, bool suspend, TenantSuspensionRequest request) : IRequest<TenantLifecycleResponse>;
