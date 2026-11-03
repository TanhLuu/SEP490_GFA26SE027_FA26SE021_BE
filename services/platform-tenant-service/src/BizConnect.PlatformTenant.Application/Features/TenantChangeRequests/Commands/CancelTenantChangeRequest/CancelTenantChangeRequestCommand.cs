using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantChangeRequests.Commands.CancelTenantChangeRequest;
public sealed record CancelTenantChangeRequestCommand(Guid tenantId, Guid requestId, TenantChangeVersion input) : IRequest<TenantChangeRequestView>;
