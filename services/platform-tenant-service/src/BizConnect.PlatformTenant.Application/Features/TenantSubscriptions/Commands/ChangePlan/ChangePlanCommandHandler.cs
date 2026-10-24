using BizConnect.PlatformTenant.Application.Tenants;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantSubscriptions.Commands.ChangePlan;

public sealed class ChangePlanCommandHandler(SubscriptionService service)
    : IRequestHandler<ChangePlanCommand, SubscriptionChangeResponse>
{
    public Task<SubscriptionChangeResponse> Handle(ChangePlanCommand request, CancellationToken cancellationToken) =>
        service.CreateNextAsync(request.TenantId, request.TargetPlanVersionId, request.Operation, cancellationToken, request.AcceptRemainingTimeLoss);
}
