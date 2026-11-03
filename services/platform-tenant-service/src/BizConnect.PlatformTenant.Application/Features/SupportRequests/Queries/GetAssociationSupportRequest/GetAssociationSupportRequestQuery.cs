using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.SupportRequests.Queries.GetAssociationSupportRequest;
public sealed record GetAssociationSupportRequestQuery(Guid tenant, Guid id) : IRequest<SupportRequestResponse>;
