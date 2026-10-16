using BizConnect.PlatformTenant.Application.Abstractions.Messaging;
using BizConnect.PlatformTenant.Application.Tenants;
using MediatR;
namespace BizConnect.PlatformTenant.Application.Features.AdminTenantOperations.Commands.ChangeSuspension;
public sealed record ChangeSuspensionCommand(Guid TenantId, bool Suspend, TenantSuspensionRequest Input) : ICommand<TenantLifecycleResponse>;
public sealed class ChangeSuspensionCommandHandler(ITenantOperationsService service) : IRequestHandler<ChangeSuspensionCommand, TenantLifecycleResponse>
{
    public Task<TenantLifecycleResponse> Handle(ChangeSuspensionCommand request, CancellationToken ct) =>
        service.ChangeSuspensionAsync(request.TenantId, request.Suspend, request.Input, ct);
}
