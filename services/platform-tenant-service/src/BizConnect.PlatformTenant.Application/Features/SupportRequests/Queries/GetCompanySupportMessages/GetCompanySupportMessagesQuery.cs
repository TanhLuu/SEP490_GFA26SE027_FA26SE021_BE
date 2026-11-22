using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.SupportRequests.Queries.GetCompanySupportMessages;
public sealed record GetCompanySupportMessagesQuery(Guid companyId, Guid requestId, int page, int size) : IRequest<SupportMessagePage>;
