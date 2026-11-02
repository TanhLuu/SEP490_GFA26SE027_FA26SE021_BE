using BizConnect.PlatformTenant.Application.Abstractions.Messaging;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.AssociationRegistrations;

namespace BizConnect.PlatformTenant.Application.Features.PagedLists.Queries.TenantSupport;
public sealed record TenantSupportQuery(Guid? TenantId, int Page, int PageSize) : IQuery<PagedResponse<SupportRequestListItemResponse>>;
