using MediatR;
using BizConnect.PlatformTenant.Domain.Enums;

using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.TenantAccess;

namespace BizConnect.PlatformTenant.Application.Features.TenantSubscriptions.Commands.ChangeTenantSubscriptionPlan;
public sealed class ChangeTenantSubscriptionPlanCommandHandler(ITenantAccessAuthorizer authorizer, TimeProvider clock, TenantSubscriptionsActions actions) : IRequestHandler<ChangeTenantSubscriptionPlanCommand, SubscriptionChangeResponse>
{
    public Task<SubscriptionChangeResponse> Handle(ChangeTenantSubscriptionPlanCommand r, CancellationToken ct)
    {
        authorizer.EnsureTenantAccess(r.TenantId, TenantPermissions.SubscriptionManage);
        if (r.TargetPlanVersionId == Guid.Empty)
            throw new ApplicationValidationException("TargetPlanVersionId is required.");
        if (r.Operation == SubscriptionOperation.CHANGE_PLAN && !r.AcceptRemainingTimeLoss)
            throw new ApplicationValidationException("Cần xác nhận mất thời gian còn lại của gói cũ trước khi đổi gói ngay.");
        return actions.PurchaseSubscriptionAsync(r.TenantId, r.TargetPlanVersionId, r.Operation, clock.GetUtcNow(), ct, r.Operation == SubscriptionOperation.CHANGE_PLAN);
    }
}
