using MediatR;

using BizConnect.PlatformTenant.Application.Features.AssociationRegistrations;

namespace BizConnect.PlatformTenant.Application.Features.SupportRequests.Queries.GetAssociationSupportRequests;
public sealed record GetAssociationSupportRequestsQuery(Guid tenant, int page, int size) : IRequest<PagedResponse<SupportRequestListItemResponse>>;
