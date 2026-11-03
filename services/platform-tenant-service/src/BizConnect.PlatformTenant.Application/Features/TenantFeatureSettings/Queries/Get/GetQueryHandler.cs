using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.TenantAccess;
using BizConnect.PlatformTenant.Application.Features.TenantWorkspace;
using BizConnect.PlatformTenant.Application.Features.TenantSubscriptions;
using BizConnect.PlatformTenant.Application.Features.PlatformCatalog;
using MediatR;
using BizConnect.PlatformTenant.Application.Features.TenantOperations.Queries.ResolveTenantFeatures;

namespace BizConnect.PlatformTenant.Application.Features.TenantFeatureSettings.Queries.Get;
public sealed class GetQueryHandler(IMediator mediator, ITenantAccessAuthorizer accessAuthorizer, TimeProvider timeProvider) : IRequestHandler<GetQuery, EffectiveEntitlementsResponse>
{
    public Task<EffectiveEntitlementsResponse> Handle(GetQuery message, CancellationToken ct)
    {
        accessAuthorizer.EnsureTenantAccess(message.TenantId, TenantPermissions.FeatureConfigure);
        return mediator.Send(new ResolveTenantFeaturesQuery(message.TenantId, timeProvider.GetUtcNow()), ct);
    }
}
