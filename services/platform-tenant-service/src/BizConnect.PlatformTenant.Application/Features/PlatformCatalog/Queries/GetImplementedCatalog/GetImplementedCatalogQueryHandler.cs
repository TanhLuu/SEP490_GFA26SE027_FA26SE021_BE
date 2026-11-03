using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.AiAdministration;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using MediatR;
using static BizConnect.PlatformTenant.Application.Features.PlatformCatalog.PlatformCatalogRules;

namespace BizConnect.PlatformTenant.Application.Features.PlatformCatalog.Queries.GetImplementedCatalog;
public sealed class GetImplementedCatalogQueryHandler : IRequestHandler<GetImplementedCatalogQuery, ImplementedCatalogResponse>
{
    public Task<ImplementedCatalogResponse> Handle(GetImplementedCatalogQuery query, CancellationToken ct) => Task.FromResult(ImplementedCatalog.Definition);
}
