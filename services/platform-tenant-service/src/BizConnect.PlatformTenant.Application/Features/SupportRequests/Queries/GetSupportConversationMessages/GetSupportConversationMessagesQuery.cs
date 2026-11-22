using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.SupportRequests.Queries.GetSupportConversationMessages;
public sealed record GetSupportConversationMessagesQuery(Guid? tenant, Guid request, int page, int size) : IRequest<SupportMessagePage>;
