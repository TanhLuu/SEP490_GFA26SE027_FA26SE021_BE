using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantOperations.Commands.ResendAdministratorAccess;
/// <summary>Sends the administrator's access again after IAM refused or lost it.</summary>
public sealed record ResendAdministratorAccessCommand(Guid TenantId, TenantSuspensionRequest Request) : IRequest<TenantLifecycleResponse>;
