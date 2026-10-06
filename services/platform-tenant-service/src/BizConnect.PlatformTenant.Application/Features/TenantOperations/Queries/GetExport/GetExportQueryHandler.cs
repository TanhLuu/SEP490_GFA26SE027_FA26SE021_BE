using BizConnect.PlatformTenant.Application.Tenants;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantOperations.Queries.GetExport;

public sealed class GetExportQueryHandler(ITenantOperationsService service)
    : IRequestHandler<GetExportQuery, TenantExportPackageResponse>
{
    public Task<TenantExportPackageResponse> Handle(GetExportQuery request, CancellationToken cancellationToken) =>
        service.GetExportAsync(request.TenantId, request.ExportPackageId, cancellationToken);
}
