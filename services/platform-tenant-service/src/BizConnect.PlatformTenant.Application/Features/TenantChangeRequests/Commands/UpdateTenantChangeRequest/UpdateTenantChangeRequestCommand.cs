using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantChangeRequests.Commands.UpdateTenantChangeRequest;
public sealed record UpdateTenantChangeRequestCommand(Guid tenantId, Guid requestId, TenantChangeRequestUpdate input) : IRequest<TenantChangeRequestView>;
