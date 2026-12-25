using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantUsage.Queries.GetTenantAiUsage;
public sealed record GetTenantAiUsageQuery(Guid TenantId) : IRequest<TenantAiUsageResponse>;
