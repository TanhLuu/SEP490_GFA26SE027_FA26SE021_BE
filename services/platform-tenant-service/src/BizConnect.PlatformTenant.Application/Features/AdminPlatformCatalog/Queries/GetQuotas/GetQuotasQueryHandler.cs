using BizConnect.PlatformTenant.Application.PlatformCatalog;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AdminPlatformCatalog.Queries.GetQuotas;

public sealed class GetQuotasQueryHandler(IPlatformCatalogService service)
    : IRequestHandler<GetQuotasQuery, IReadOnlyList<QuotaDefinitionResponse>>
{
    public Task<IReadOnlyList<QuotaDefinitionResponse>> Handle(GetQuotasQuery request, CancellationToken cancellationToken) =>
        service.GetQuotasAsync(cancellationToken);
}
