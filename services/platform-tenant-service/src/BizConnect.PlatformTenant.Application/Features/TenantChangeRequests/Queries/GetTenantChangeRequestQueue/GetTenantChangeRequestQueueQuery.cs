using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantChangeRequests.Queries.GetTenantChangeRequestQueue;
public sealed record GetTenantChangeRequestQueueQuery(Guid? tenantId, string? status) : IRequest<IReadOnlyList<TenantChangeRequestView>>;
