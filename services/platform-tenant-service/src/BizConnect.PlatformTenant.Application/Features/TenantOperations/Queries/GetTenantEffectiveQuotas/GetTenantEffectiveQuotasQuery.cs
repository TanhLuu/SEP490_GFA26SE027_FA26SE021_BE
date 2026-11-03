using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantOperations.Queries.GetTenantEffectiveQuotas;
public sealed record GetTenantEffectiveQuotasQuery(Guid tenantId) : IRequest<EffectiveQuotasResponse>;
