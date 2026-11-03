using BizConnect.PlatformTenant.Application.Abstractions.Messaging;

namespace BizConnect.PlatformTenant.Application.Features.PlatformCatalog.Queries.GetQuotas;
public sealed record GetQuotasQuery() : IQuery<IReadOnlyList<QuotaDefinitionResponse>>;
