using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.SupportRequests.Queries.GetCompanySupportRecipients;
public sealed record GetCompanySupportRecipientsQuery(Guid companyId) : IRequest<IReadOnlyList<SupportRecipient>>;
