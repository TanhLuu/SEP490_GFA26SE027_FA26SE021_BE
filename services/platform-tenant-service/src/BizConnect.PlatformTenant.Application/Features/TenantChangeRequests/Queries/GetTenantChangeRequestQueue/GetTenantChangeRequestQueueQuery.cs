using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantChangeRequests.Queries.GetTenantChangeRequestQueue;
public sealed record GetTenantChangeRequestQueueQuery(Guid? tenantId, string? status, bool reviewOverdue = false) : IRequest<IReadOnlyList<TenantChangeRequestView>>;
