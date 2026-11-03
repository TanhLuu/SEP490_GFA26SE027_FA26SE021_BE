using BizConnect.PlatformTenant.Application.Abstractions.Messaging;
using BizConnect.PlatformTenant.Application.Features.AssociationRegistrations;

namespace BizConnect.PlatformTenant.Application.Features.PagedLists.Queries.Mine;
public sealed record MineQuery(Guid AccountId, int Page, int PageSize) : IQuery<PagedResponse<AssociationRegistrationListItemResponse>>;
