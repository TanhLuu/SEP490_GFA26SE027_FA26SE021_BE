using BizConnect.PlatformTenant.Application.Abstractions.Messaging;
using BizConnect.PlatformTenant.Application.Features.AssociationRegistrations;

namespace BizConnect.PlatformTenant.Application.Features.SupportRequests.Queries.GetAdminSupportRequests;
public sealed record GetAdminSupportRequestsQuery(Guid? TenantId, int Page, int PageSize, SupportRequestFilter? Filter = null) : IQuery<PagedResponse<SupportRequestListItemResponse>>;
