using MediatR;
using BizConnect.PlatformTenant.Application.Common;

namespace BizConnect.PlatformTenant.Application.Features.TenantOperations.Queries.TenantOperationsGetEffectiveFeatures;
public sealed record TenantOperationsGetEffectiveFeaturesQuery(Guid tenantId) : IRequest<EffectiveEntitlementsResponse>;
