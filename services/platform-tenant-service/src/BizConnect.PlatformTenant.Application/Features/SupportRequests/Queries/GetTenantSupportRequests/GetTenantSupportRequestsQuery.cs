using BizConnect.PlatformTenant.Application.Abstractions.Messaging;
using BizConnect.PlatformTenant.Application.Features.AssociationRegistrations;

namespace BizConnect.PlatformTenant.Application.Features.SupportRequests.Queries.GetTenantSupportRequests;
public sealed record GetTenantSupportRequestsQuery(Guid? TenantId, int Page, int PageSize) : IQuery<PagedResponse<SupportRequestListItemResponse>>;
