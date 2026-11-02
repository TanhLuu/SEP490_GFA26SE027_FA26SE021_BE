using MediatR;
using BizConnect.PlatformTenant.Application.Common;

namespace BizConnect.PlatformTenant.Application.Features.TenantOperations.Queries.TenantOperationsGetUsage;
public sealed record TenantOperationsGetUsageQuery(Guid tenantId, Guid? quotaId, DateTimeOffset? periodStart, DateTimeOffset? periodEnd) : IRequest<IReadOnlyList<TenantUsageResponse>>;
