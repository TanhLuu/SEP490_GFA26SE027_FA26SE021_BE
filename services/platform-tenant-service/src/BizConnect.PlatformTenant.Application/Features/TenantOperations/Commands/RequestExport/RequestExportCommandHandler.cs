using BizConnect.PlatformTenant.Application.Tenants;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantOperations.Commands.RequestExport;

public sealed class RequestExportCommandHandler(ITenantOperationsService service)
    : IRequestHandler<RequestExportCommand, TenantExportPackageResponse>
{
    public Task<TenantExportPackageResponse> Handle(RequestExportCommand request, CancellationToken cancellationToken) =>
        service.RequestExportAsync(request.TenantId, cancellationToken);
}
