using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantChangeRequests.Commands.SubmitTenantChangeRequest;
public sealed record SubmitTenantChangeRequestCommand(Guid tenantId, Guid requestId, TenantChangeVersion input) : IRequest<TenantChangeRequestView>;
