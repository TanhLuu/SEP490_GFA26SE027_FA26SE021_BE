using BizConnect.PlatformTenant.Application.Abstractions.Messaging;

namespace BizConnect.PlatformTenant.Application.Features.TenantSubscriptions.Queries.GetCurrentTenantSubscription;
public sealed record GetCurrentTenantSubscriptionQuery(Guid TenantId) : IQuery<SubscriptionResponse>;
