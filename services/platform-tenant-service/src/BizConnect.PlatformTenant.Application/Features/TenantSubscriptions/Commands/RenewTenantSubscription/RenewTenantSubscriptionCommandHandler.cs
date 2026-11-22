using MediatR;
using BizConnect.PlatformTenant.Domain.Enums;

using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.TenantAccess;

namespace BizConnect.PlatformTenant.Application.Features.TenantSubscriptions.Commands.RenewTenantSubscription;
public sealed class RenewTenantSubscriptionCommandHandler(ITenantAccessAuthorizer authorizer, TimeProvider clock, TenantSubscriptionsActions actions) : IRequestHandler<RenewTenantSubscriptionCommand, SubscriptionChangeResponse>
{
    public Task<SubscriptionChangeResponse> Handle(RenewTenantSubscriptionCommand r, CancellationToken ct)
    {
        authorizer.EnsureTenantAccess(r.TenantId, TenantPermissions.SubscriptionManage);
        if (r.Request.ExpectedPlanVersionId == Guid.Empty || r.Request.ExpectedSubscriptionId == Guid.Empty)
            throw new ApplicationValidationException("Vui lòng xem thông tin gia hạn trước khi xác nhận.");
        return actions.PurchaseSubscriptionAsync(r.TenantId, r.Request.ExpectedPlanVersionId, SubscriptionOperation.RENEW, clock.GetUtcNow(), ct, false, r.Request.ExpectedSubscriptionId);
    }
}
