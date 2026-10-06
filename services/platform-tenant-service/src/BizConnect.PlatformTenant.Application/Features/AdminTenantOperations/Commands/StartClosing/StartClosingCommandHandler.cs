using BizConnect.PlatformTenant.Application.Tenants;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AdminTenantOperations.Commands.StartClosing;

public sealed class StartClosingCommandHandler(ITenantOperationsService service)
    : IRequestHandler<StartClosingCommand, TenantLifecycleResponse>
{
    public Task<TenantLifecycleResponse> Handle(StartClosingCommand request, CancellationToken cancellationToken) =>
        service.StartClosingAsync(request.TenantId, request.Request, cancellationToken);
}
