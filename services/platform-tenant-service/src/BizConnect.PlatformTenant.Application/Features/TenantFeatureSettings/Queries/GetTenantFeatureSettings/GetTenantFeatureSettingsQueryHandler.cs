using MediatR;

using BizConnect.PlatformTenant.Application.Features.TenantOperations;
using BizConnect.PlatformTenant.Application.Features.TenantAccess;

namespace BizConnect.PlatformTenant.Application.Features.TenantFeatureSettings.Queries.GetTenantFeatureSettings;
public sealed class GetTenantFeatureSettingsQueryHandler(ITenantAccessAuthorizer accessAuthorizer, TimeProvider timeProvider, TenantOperationsActions tenantOperationsActions) : IRequestHandler<GetTenantFeatureSettingsQuery, EffectiveEntitlementsResponse>
{
    public Task<EffectiveEntitlementsResponse> Handle(GetTenantFeatureSettingsQuery message, CancellationToken ct)
    {
        accessAuthorizer.EnsureTenantAccess(message.TenantId, TenantPermissions.FeatureConfigure);
        return tenantOperationsActions.ResolveTenantFeaturesAsync(message.TenantId, timeProvider.GetUtcNow(), ct);
    }
}
