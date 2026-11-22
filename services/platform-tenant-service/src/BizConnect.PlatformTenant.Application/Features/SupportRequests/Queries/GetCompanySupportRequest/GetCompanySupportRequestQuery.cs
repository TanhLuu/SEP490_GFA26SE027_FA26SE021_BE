using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.SupportRequests.Queries.GetCompanySupportRequest;
public sealed record GetCompanySupportRequestQuery(Guid companyId, Guid requestId) : IRequest<SupportRequestResponse>;
