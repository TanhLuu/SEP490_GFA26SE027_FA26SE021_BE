using MediatR;
using BizConnect.PlatformTenant.Application.Features.IntegrationEvents;
using BizConnect.PlatformTenant.Domain.Enums;

using static BizConnect.PlatformTenant.Application.Features.TenantSubscriptions.SubscriptionRules;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.TenantAccess;

namespace BizConnect.PlatformTenant.Application.Features.TenantSubscriptions.Commands.ReconcileTenantSubscription;
public sealed class ReconcileTenantSubscriptionCommandHandler(ISubscriptionReadStore reads, ITenantAccessAuthorizer authorizer, TimeProvider clock, TenantSubscriptionsActions tenantSubscriptionsActions, ISubscriptionInvoiceSynchronization? synchronization = null) : IRequestHandler<ReconcileTenantSubscriptionCommand, SubscriptionResponse>
{
    public async Task<SubscriptionResponse> Handle(ReconcileTenantSubscriptionCommand r, CancellationToken ct)
    {
        authorizer.EnsureTenantAccess(r.TenantId, TenantPermissions.SubscriptionManage);
        if (synchronization is null)
            throw new ServiceUnavailableException("Subscription synchronization is unavailable.");
        await synchronization.SynchronizeAsync(r.TenantId, r.SubscriptionId, null, ct);
        var tenantId = r.TenantId;
        var subscriptionId = r.SubscriptionId;
        var now = clock.GetUtcNow();
        {
            var term = await reads.FindAsync(tenantId, subscriptionId, ct) ?? throw new NotFoundException("Subscription was not found in this Tenant.");
            var immediate = term.Status == TenantSubscriptionStatus.PENDING_PAYMENT && (await ReadInstructionsAsync([subscriptionId], ct)).Contains(subscriptionId);
            return Map(term, now, immediate);
        }
    }

    private Task<HashSet<Guid>> ReadInstructionsAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct) => tenantSubscriptionsActions.GetImmediateChangeInstructionsAsync(ids, ct);
}
