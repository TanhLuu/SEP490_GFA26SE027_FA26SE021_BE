using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.SupportRequests.Queries.GetAssociationSupportMessages;
public sealed record GetAssociationSupportMessagesQuery(Guid tenant, Guid id, int page, int size) : IRequest<SupportMessagePage>;
