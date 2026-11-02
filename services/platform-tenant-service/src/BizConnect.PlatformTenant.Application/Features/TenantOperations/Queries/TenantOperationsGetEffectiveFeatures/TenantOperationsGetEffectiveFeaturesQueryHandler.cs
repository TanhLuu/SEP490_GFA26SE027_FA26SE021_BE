using BizConnect.PlatformTenant.Application.Features.TenantOperations.Queries.ResolveTenantFeatures;
using BizConnect.PlatformTenant.Application.Features.TenantOperations.Queries.ResolveTenantQuotas;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.TenantAccess;
using BizConnect.PlatformTenant.Application.Features.TenantOperations;
using BizConnect.PlatformTenant.Application.Features.TenantWorkspace;
using BizConnect.PlatformTenant.Application.Features.TenantUsage;
using BizConnect.PlatformTenant.Application.Features.TenantSubscriptions;
using BizConnect.PlatformTenant.Application.Features.PlatformCatalog;
using BizConnect.PlatformTenant.Application.IntegrationEvents;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Domain.Exceptions;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantOperations.Queries.TenantOperationsGetEffectiveFeatures;
public sealed class TenantOperationsGetEffectiveFeaturesQueryHandler(IMediator mediator, ITenantAccessAuthorizer accessAuthorizer, TimeProvider timeProvider) : IRequestHandler<TenantOperationsGetEffectiveFeaturesQuery, EffectiveEntitlementsResponse>
{
    public async Task<EffectiveEntitlementsResponse> Handle(TenantOperationsGetEffectiveFeaturesQuery message, CancellationToken token)
    {
        Guid tenantId = message.tenantId;
        CancellationToken cancellationToken = token;
        accessAuthorizer.EnsureTenantAccess(tenantId, TenantPermissions.FeatureRead);
        return await mediator.Send(new ResolveTenantFeaturesQuery(tenantId, timeProvider.GetUtcNow()), token);
    }
}
