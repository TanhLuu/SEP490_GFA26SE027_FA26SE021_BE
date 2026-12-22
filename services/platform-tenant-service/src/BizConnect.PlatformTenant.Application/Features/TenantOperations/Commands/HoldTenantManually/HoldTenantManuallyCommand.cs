using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantOperations.Commands.HoldTenantManually;
/// <summary>Keeps a suspension raised by the legal check until the platform lifts it by hand.</summary>
public sealed record HoldTenantManuallyCommand(Guid TenantId, TenantSuspensionRequest Request) : IRequest<TenantLifecycleResponse>;
