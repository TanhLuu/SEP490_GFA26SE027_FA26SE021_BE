using BizConnect.PlatformTenant.Domain.Entities;

namespace BizConnect.PlatformTenant.Application.Features.TenantSubscriptions;
public sealed record SubscriptionPageData(TenantSubscription[] Items, int Count);
