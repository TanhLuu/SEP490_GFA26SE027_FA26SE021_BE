using MediatR;

using static BizConnect.PlatformTenant.Application.Features.PlatformCatalog.PlatformCatalogRules;

namespace BizConnect.PlatformTenant.Application.Features.PlatformCatalog.Queries.GetQuotas;
public sealed class GetQuotasQueryHandler(IQuotaCatalogStore quotaStore) : IRequestHandler<GetQuotasQuery, IReadOnlyList<QuotaDefinitionResponse>>
{
    public async Task<IReadOnlyList<QuotaDefinitionResponse>> Handle(GetQuotasQuery message, CancellationToken cancellationToken)
    {
        var quotas = await quotaStore.GetQuotasAsync(cancellationToken);
        return quotas.OrderBy(quota => quota.Code).Select(MapQuota).ToArray();
    }
}
