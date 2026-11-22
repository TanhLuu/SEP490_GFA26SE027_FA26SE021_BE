using BizConnect.PlatformTenant.Application.Abstractions.Messaging;

namespace BizConnect.PlatformTenant.Application.Features.TenantSubscriptions.Queries.GetTenantSubscription;
public sealed record GetTenantSubscriptionQuery(Guid TenantId, Guid SubscriptionId) : IQuery<SubscriptionResponse>;
