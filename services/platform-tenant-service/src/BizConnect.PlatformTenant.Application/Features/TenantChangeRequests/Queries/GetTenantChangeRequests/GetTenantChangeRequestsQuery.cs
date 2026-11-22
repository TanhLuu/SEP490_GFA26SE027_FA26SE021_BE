using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantChangeRequests.Queries.GetTenantChangeRequests;
public sealed record GetTenantChangeRequestsQuery(Guid tenantId) : IRequest<IReadOnlyList<TenantChangeRequestView>>;
