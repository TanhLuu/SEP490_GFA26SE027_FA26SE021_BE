using MediatR;

using BizConnect.PlatformTenant.Application.Features.AssociationRegistrations;

namespace BizConnect.PlatformTenant.Application.Features.SupportRequests.Queries.GetCompanySupportRequests;
public sealed record GetCompanySupportRequestsQuery(Guid companyId, int page, int pageSize) : IRequest<PagedResponse<SupportRequestListItemResponse>>;
