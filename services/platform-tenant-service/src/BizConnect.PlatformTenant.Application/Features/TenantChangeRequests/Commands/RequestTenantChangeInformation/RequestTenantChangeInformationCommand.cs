using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantChangeRequests.Commands.RequestTenantChangeInformation;
public sealed record RequestTenantChangeInformationCommand(Guid requestId, TenantChangeDecision input) : IRequest<TenantChangeRequestView>;
