using BizConnect.PlatformTenant.Application.Abstractions.Messaging;
using BizConnect.PlatformTenant.Application.Features.AssociationRegistrations;

namespace BizConnect.PlatformTenant.Application.Features.SupportRequests.Queries.GetMySupportRequests;
public sealed record GetMySupportRequestsQuery(Guid AccountId, int Page, int PageSize) : IQuery<PagedResponse<AssociationRegistrationListItemResponse>>;
