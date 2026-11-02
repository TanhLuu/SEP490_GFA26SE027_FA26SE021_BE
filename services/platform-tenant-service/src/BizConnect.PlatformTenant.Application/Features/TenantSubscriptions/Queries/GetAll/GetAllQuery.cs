using BizConnect.PlatformTenant.Application.Abstractions.Messaging;
using BizConnect.PlatformTenant.Application.Features.AssociationRegistrations;
using BizConnect.PlatformTenant.Application.Features.TenantWorkspace;

namespace BizConnect.PlatformTenant.Application.Features.TenantSubscriptions.Queries.GetAll;
public sealed record GetAllQuery(Guid TenantId, int Page, int PageSize) : IQuery<PagedResponse<SubscriptionResponse>>;
