using MediatR;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.AssociationRegistrations;
using BizConnect.PlatformTenant.Application.Features.TenantWorkspace;

namespace BizConnect.PlatformTenant.Application.Features.AssociationSupport.Queries.AssociationSupportList;
public sealed record AssociationSupportListQuery(Guid tenant, int page, int size) : IRequest<PagedResponse<SupportRequestListItemResponse>>;
