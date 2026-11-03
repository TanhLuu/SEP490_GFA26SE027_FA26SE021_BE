using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantChangeRequests.Commands.ApproveTenantChangeRequest;
public sealed record ApproveTenantChangeRequestCommand(Guid requestId, TenantChangeDecision input) : IRequest<TenantChangeRequestView>;
