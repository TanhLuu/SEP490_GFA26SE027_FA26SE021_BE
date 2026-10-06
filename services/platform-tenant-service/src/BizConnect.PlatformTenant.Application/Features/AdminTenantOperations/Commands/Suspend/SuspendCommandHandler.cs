using BizConnect.PlatformTenant.Application.Tenants;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AdminTenantOperations.Commands.Suspend;

public sealed class SuspendCommandHandler(ITenantOperationsService service)
    : IRequestHandler<SuspendCommand, TenantLifecycleResponse>
{
    public Task<TenantLifecycleResponse> Handle(SuspendCommand request, CancellationToken cancellationToken) =>
        service.SuspendAsync(request.TenantId, request.Request, cancellationToken);
}
