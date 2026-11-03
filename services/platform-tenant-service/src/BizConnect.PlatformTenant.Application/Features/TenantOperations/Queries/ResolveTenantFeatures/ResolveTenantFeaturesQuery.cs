using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.TenantAccess;
using BizConnect.PlatformTenant.Application.Features.TenantWorkspace;
using BizConnect.PlatformTenant.Application.Features.TenantSubscriptions;
using BizConnect.PlatformTenant.Application.Features.PlatformCatalog;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantOperations.Queries.ResolveTenantFeatures;
public sealed record ResolveTenantFeaturesQuery(Guid TenantId, DateTimeOffset At) : IRequest<EffectiveEntitlementsResponse>;
