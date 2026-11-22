using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantOperations.Queries.GetTenantUsage;
public sealed record GetTenantUsageQuery(Guid tenantId, Guid? quotaId, DateTimeOffset? periodStart, DateTimeOffset? periodEnd) : IRequest<IReadOnlyList<TenantUsageResponse>>;
