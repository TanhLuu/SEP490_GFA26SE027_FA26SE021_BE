using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.PlatformCatalog.Queries.GetImplementedCatalog;
public sealed record GetImplementedCatalogQuery : IRequest<ImplementedCatalogResponse>;
