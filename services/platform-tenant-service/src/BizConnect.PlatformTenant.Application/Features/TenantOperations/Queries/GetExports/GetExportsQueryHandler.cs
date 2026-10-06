using BizConnect.PlatformTenant.Application.Tenants;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantOperations.Queries.GetExports;

public sealed class GetExportsQueryHandler(ITenantOperationsService service)
    : IRequestHandler<GetExportsQuery, IReadOnlyList<TenantExportPackageResponse>>
{
    public Task<IReadOnlyList<TenantExportPackageResponse>> Handle(GetExportsQuery request, CancellationToken cancellationToken) =>
        service.GetExportsAsync(request.TenantId, cancellationToken);
}
