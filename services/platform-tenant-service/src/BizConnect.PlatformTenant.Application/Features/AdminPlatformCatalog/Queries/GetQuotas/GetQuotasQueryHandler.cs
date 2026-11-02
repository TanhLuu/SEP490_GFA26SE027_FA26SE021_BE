using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.AiAdministration;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Application.Features.PlatformCatalog;
using MediatR;
using static BizConnect.PlatformTenant.Application.Features.PlatformCatalog.PlatformCatalogRules;

namespace BizConnect.PlatformTenant.Application.Features.AdminPlatformCatalog.Queries.GetQuotas;
public sealed class GetQuotasQueryHandler(IQuotaCatalogStore quotaStore) : IRequestHandler<GetQuotasQuery, IReadOnlyList<QuotaDefinitionResponse>>
{
    public async Task<IReadOnlyList<QuotaDefinitionResponse>> Handle(GetQuotasQuery message, CancellationToken token)
    {
        CancellationToken cancellationToken = token;
        var quotas = await quotaStore.GetQuotasAsync(cancellationToken);
        return quotas.OrderBy(quota => quota.Code).Select(MapQuota).ToArray();
    }
}
