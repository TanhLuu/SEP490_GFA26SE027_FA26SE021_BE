using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantChangeRequests.Commands.RecallTenantChangeRequest;
public sealed record RecallTenantChangeRequestCommand(Guid tenantId, Guid requestId, TenantChangeVersion input) : IRequest<TenantChangeRequestView>;
