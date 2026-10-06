using BizConnect.PlatformTenant.Application.Tenants;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AdminTenantOperations.Commands.Reactivate;

public sealed class ReactivateCommandHandler(ITenantOperationsService service)
    : IRequestHandler<ReactivateCommand, TenantLifecycleResponse>
{
    public Task<TenantLifecycleResponse> Handle(ReactivateCommand request, CancellationToken cancellationToken) =>
        service.ReactivateAsync(request.TenantId, request.Request, cancellationToken);
}
