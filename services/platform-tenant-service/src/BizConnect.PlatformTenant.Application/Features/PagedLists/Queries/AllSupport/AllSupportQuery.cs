using BizConnect.PlatformTenant.Application.Abstractions.Messaging;
using BizConnect.PlatformTenant.Application.Abstractions;
using BizConnect.PlatformTenant.Application.AssociationRegistrations;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.PagedLists.Queries.AllSupport;

public sealed record AllSupportQuery(
    Guid? TenantId,
    int Page,
    int PageSize) : IQuery<PagedResponse<SupportRequestListItemResponse>>;
