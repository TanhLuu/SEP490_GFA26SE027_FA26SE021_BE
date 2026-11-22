using MediatR;

using static BizConnect.PlatformTenant.Application.Features.TenantSubscriptions.SubscriptionRules;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.TenantAccess;

namespace BizConnect.PlatformTenant.Application.Features.TenantSubscriptions.Queries.GetCurrentTenantSubscription;
public sealed class GetCurrentTenantSubscriptionQueryHandler(ISubscriptionReadStore reads, ITenantAccessAuthorizer authorizer, TimeProvider clock) : IRequestHandler<GetCurrentTenantSubscriptionQuery, SubscriptionResponse>
{
    public async Task<SubscriptionResponse> Handle(GetCurrentTenantSubscriptionQuery r, CancellationToken ct)
    {
        authorizer.EnsureTenantAccess(r.TenantId, TenantPermissions.SubscriptionRead);
        var now = clock.GetUtcNow();
        if (!await reads.ExistsAsync(r.TenantId, ct))
            throw new NotFoundException("Tenant was not found.");
        var terms = await reads.ActiveAsync(r.TenantId, ct);
        return Map(CurrentSubscriptionResolver.Resolve(terms, now) ?? throw new NotFoundException("Tenant has no current effective subscription."), now);
    }
}
