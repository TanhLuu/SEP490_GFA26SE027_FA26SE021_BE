using BizConnect.B2BNetworking.Application.Features.Directory;
using MediatR;
using BizConnect.B2BNetworking.Application.Abstractions.Messaging;

namespace BizConnect.B2BNetworking.Application.Features.Messaging.Queries.GetMessages;

public sealed record GetMessagesQuery(Guid CompanyId, Guid ConversationId, int Page = 1, int PageSize = 20) : IQuery<PagedResult<MessageView>>;
