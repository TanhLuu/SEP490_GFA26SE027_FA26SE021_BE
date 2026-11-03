using BizConnect.PlatformTenant.Application.Abstractions.Messaging;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.AssociationRegistrations;

namespace BizConnect.PlatformTenant.Application.Features.PagedLists.Queries.AllSupport;
public sealed record AllSupportQuery(Guid? TenantId, int Page, int PageSize, SupportRequestFilter? Filter = null) : IQuery<PagedResponse<SupportRequestListItemResponse>>;
