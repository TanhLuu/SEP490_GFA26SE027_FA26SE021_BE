using MediatR;

using BizConnect.PlatformTenant.Application.Features.TenantAccess;

namespace BizConnect.PlatformTenant.Application.Features.TenantOperations.Queries.GetTenantEffectiveQuotas;
public sealed class GetTenantEffectiveQuotasQueryHandler(ITenantAccessAuthorizer accessAuthorizer, TimeProvider timeProvider, TenantOperationsActions tenantOperationsActions) : IRequestHandler<GetTenantEffectiveQuotasQuery, EffectiveQuotasResponse>
{
    public async Task<EffectiveQuotasResponse> Handle(GetTenantEffectiveQuotasQuery message, CancellationToken cancellationToken)
    {
        Guid tenantId = message.tenantId;
        accessAuthorizer.EnsureTenantAccess(tenantId, TenantPermissions.QuotaRead);
        return await tenantOperationsActions.ResolveTenantQuotasAsync(tenantId, timeProvider.GetUtcNow(), cancellationToken);
    }
}
