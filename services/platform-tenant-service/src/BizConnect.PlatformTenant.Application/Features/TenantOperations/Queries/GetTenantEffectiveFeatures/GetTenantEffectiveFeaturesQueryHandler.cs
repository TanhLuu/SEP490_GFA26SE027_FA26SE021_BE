using MediatR;

using BizConnect.PlatformTenant.Application.Features.TenantAccess;

namespace BizConnect.PlatformTenant.Application.Features.TenantOperations.Queries.GetTenantEffectiveFeatures;
public sealed class GetTenantEffectiveFeaturesQueryHandler(ITenantAccessAuthorizer accessAuthorizer, TimeProvider timeProvider, TenantOperationsActions tenantOperationsActions) : IRequestHandler<GetTenantEffectiveFeaturesQuery, EffectiveEntitlementsResponse>
{
    public async Task<EffectiveEntitlementsResponse> Handle(GetTenantEffectiveFeaturesQuery message, CancellationToken cancellationToken)
    {
        Guid tenantId = message.tenantId;
        accessAuthorizer.EnsureTenantAccess(tenantId, TenantPermissions.FeatureRead);
        return await tenantOperationsActions.ResolveTenantFeaturesAsync(tenantId, timeProvider.GetUtcNow(), cancellationToken);
    }
}
