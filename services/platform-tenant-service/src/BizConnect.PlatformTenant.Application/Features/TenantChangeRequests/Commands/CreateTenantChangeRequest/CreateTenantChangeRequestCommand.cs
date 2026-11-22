using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantChangeRequests.Commands.CreateTenantChangeRequest;
public sealed record CreateTenantChangeRequestCommand(Guid tenantId, TenantChangeRequestInput input) : IRequest<TenantChangeRequestView>;
