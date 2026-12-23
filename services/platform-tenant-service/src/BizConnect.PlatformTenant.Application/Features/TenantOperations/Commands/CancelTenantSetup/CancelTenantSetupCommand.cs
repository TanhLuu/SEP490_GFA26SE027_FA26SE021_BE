using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantOperations.Commands.CancelTenantSetup;
/// <summary>Ends the setup of an association that never operated.</summary>
public sealed record CancelTenantSetupCommand(Guid TenantId, TenantSuspensionRequest Request) : IRequest<TenantLifecycleResponse>;
