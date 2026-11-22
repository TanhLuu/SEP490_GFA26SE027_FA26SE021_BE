using BizConnect.PlatformTenant.Application.Abstractions.Messaging;
using BizConnect.PlatformTenant.Application.Features.AssociationRegistrations;

namespace BizConnect.PlatformTenant.Application.Features.TenantSubscriptions.Queries.GetTenantSubscriptions;
public sealed record GetTenantSubscriptionsQuery(Guid TenantId, int Page, int PageSize) : IQuery<PagedResponse<SubscriptionResponse>>;
