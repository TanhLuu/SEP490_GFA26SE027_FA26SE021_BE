using MediatR;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.AssociationRegistrations;

namespace BizConnect.PlatformTenant.Application.Features.CompanySupport.Queries.CompanySupportMessages;
public sealed record CompanySupportMessagesQuery(Guid companyId, Guid requestId, int page, int size) : IRequest<SupportMessagePage>;
