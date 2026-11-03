using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Application.Features.Directory;
using MediatR;

namespace BizConnect.B2BNetworking.Application.Features.Messaging.Queries.GetMessages;

public sealed class GetMessagesQueryHandler(ICurrentActor actor, IMessagingStore repository) : IRequestHandler<GetMessagesQuery, PagedResult<MessageView>>
{
    public async Task<PagedResult<MessageView>> Handle(GetMessagesQuery r, CancellationToken ct)
    {
        var account = MessagingAuthorization.Owner(actor, r.CompanyId);
        _ = new Pagination(r.Page, r.PageSize).Offset;
        _ = await repository.GetConversationAsync(r.CompanyId, r.ConversationId, ct) ?? throw new RequestFailure(404, "CONVERSATION_NOT_FOUND");
        return await repository.ListAsync(r.ConversationId, account, r.Page, r.PageSize, ct);
    }
}
