using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantOperations.Commands.CloseTenant;
/// <summary>Closes a suspended association once nothing is left to settle.</summary>
public sealed record CloseTenantCommand(Guid TenantId, TenantSuspensionRequest Request) : IRequest<TenantLifecycleResponse>;
