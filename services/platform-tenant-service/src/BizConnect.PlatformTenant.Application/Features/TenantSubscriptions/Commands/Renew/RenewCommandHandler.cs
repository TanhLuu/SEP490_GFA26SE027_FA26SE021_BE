using BizConnect.PlatformTenant.Application.Tenants;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantSubscriptions.Commands.Renew;

public sealed class RenewCommandHandler(SubscriptionService service)
    : IRequestHandler<RenewCommand, SubscriptionChangeResponse>
{
    public Task<SubscriptionChangeResponse> Handle(RenewCommand request, CancellationToken cancellationToken) =>
        service.CreateNextAsync(request.TenantId, request.TargetPlanVersionId, request.Operation, cancellationToken);
}
