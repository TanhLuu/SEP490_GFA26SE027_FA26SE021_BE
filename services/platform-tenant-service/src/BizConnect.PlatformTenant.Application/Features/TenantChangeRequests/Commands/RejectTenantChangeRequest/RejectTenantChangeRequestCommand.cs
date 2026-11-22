using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantChangeRequests.Commands.RejectTenantChangeRequest;
public sealed record RejectTenantChangeRequestCommand(Guid requestId, TenantChangeDecision input) : IRequest<TenantChangeRequestView>;
