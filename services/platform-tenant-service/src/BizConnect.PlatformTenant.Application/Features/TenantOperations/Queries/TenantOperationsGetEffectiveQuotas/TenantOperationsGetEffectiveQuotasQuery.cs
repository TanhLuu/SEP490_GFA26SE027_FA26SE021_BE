using MediatR;
using BizConnect.PlatformTenant.Application.Common;

namespace BizConnect.PlatformTenant.Application.Features.TenantOperations.Queries.TenantOperationsGetEffectiveQuotas;
public sealed record TenantOperationsGetEffectiveQuotasQuery(Guid tenantId) : IRequest<EffectiveQuotasResponse>;
