using BizConnect.PlatformTenant.Application.Tenants;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AdminTenantOperations.Commands.Close;

public sealed class CloseCommandHandler(ITenantOperationsService service)
    : IRequestHandler<CloseCommand, TenantLifecycleResponse>
{
    public Task<TenantLifecycleResponse> Handle(CloseCommand request, CancellationToken cancellationToken) =>
        service.CloseAsync(request.TenantId, request.Request, cancellationToken);
}
