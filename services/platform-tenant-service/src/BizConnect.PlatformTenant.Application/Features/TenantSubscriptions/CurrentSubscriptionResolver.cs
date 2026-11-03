using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Domain.Entities;

namespace BizConnect.PlatformTenant.Application.Features.TenantSubscriptions;
public static class CurrentSubscriptionResolver
{
    public static TenantSubscription? Resolve(IEnumerable<TenantSubscription> subscriptions, DateTimeOffset now)
    {
        var current = subscriptions.Where(term => term.IsCurrentAt(now)).Take(2).ToArray();
        if (current.Length > 1)
            throw new ConflictException("Inconsistent subscription state: multiple ACTIVE terms overlap at the requested time.");
        return current.SingleOrDefault();
    }
}
