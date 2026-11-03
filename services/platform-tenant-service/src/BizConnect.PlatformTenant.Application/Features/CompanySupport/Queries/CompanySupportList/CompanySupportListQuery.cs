using MediatR;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.AssociationRegistrations;

namespace BizConnect.PlatformTenant.Application.Features.CompanySupport.Queries.CompanySupportList;
public sealed record CompanySupportListQuery(Guid companyId, int page, int pageSize) : IRequest<PagedResponse<SupportRequestListItemResponse>>;
