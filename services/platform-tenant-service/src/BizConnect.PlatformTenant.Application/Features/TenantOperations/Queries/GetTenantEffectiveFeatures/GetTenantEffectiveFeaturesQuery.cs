using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantOperations.Queries.GetTenantEffectiveFeatures;
public sealed record GetTenantEffectiveFeaturesQuery(Guid tenantId) : IRequest<EffectiveEntitlementsResponse>;
