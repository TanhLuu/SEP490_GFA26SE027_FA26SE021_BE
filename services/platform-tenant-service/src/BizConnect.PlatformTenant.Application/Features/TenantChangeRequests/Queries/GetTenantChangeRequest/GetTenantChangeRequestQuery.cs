using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantChangeRequests.Queries.GetTenantChangeRequest;
public sealed record GetTenantChangeRequestQuery(Guid? tenantId, Guid requestId) : IRequest<TenantChangeRequestView>;
