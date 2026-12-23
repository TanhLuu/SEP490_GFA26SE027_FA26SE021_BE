using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantOperations.Commands.ReactivateTenant;
/// <summary>Reopens a closed association; it always comes back suspended.</summary>
public sealed record ReactivateTenantCommand(Guid TenantId, TenantSuspensionRequest Request) : IRequest<TenantLifecycleResponse>;
