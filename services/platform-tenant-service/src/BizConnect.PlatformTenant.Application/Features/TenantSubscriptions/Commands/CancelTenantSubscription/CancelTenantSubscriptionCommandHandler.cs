using MediatR;

using BizConnect.PlatformTenant.Application.Features.TenantAccess;

namespace BizConnect.PlatformTenant.Application.Features.TenantSubscriptions.Commands.CancelTenantSubscription;
public sealed class CancelTenantSubscriptionCommandHandler(ITenantAccessAuthorizer authorizer, TimeProvider clock, TenantSubscriptionsActions tenantSubscriptionsActions) : IRequestHandler<CancelTenantSubscriptionCommand, SubscriptionResponse>
{
    public Task<SubscriptionResponse> Handle(CancelTenantSubscriptionCommand r, CancellationToken ct)
    {
        authorizer.EnsureTenantAccess(r.TenantId, TenantPermissions.SubscriptionManage);
        return tenantSubscriptionsActions.CancelSubscriptionPurchaseAsync(r.TenantId, r.SubscriptionId, SubscriptionCancellationReasons.RequestedByAssociation, clock.GetUtcNow(), false, ct);
    }
}
