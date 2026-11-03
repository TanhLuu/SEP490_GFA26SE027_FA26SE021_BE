using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.PlatformCatalog.Queries.GetImplementedCatalog;
public sealed class GetImplementedCatalogQueryHandler : IRequestHandler<GetImplementedCatalogQuery, ImplementedCatalogResponse>
{
    public Task<ImplementedCatalogResponse> Handle(GetImplementedCatalogQuery query, CancellationToken ct) => Task.FromResult(ImplementedCatalog.Definition);
}
