using MediatR;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.AssociationRegistrations;

namespace BizConnect.PlatformTenant.Application.Features.CompanySupport.Queries.CompanySupportRecipients;
public sealed record CompanySupportRecipientsQuery(Guid companyId) : IRequest<IReadOnlyList<SupportRecipient>>;
