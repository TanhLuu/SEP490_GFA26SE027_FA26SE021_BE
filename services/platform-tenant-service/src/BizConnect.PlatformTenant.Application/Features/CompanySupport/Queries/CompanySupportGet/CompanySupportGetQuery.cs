using MediatR;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.AssociationRegistrations;

namespace BizConnect.PlatformTenant.Application.Features.CompanySupport.Queries.CompanySupportGet;
public sealed record CompanySupportGetQuery(Guid companyId, Guid requestId) : IRequest<SupportRequestResponse>;
