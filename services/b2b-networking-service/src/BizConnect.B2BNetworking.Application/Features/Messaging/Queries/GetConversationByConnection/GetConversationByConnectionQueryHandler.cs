using BizConnect.B2BNetworking.Application.Common;
using MediatR;

namespace BizConnect.B2BNetworking.Application.Features.Messaging.Queries.GetConversationByConnection;

public sealed class GetConversationByConnectionQueryHandler(ICurrentActor actor, IMessagingStore repository) : IRequestHandler<GetConversationByConnectionQuery, ConversationView>
{
    public async Task<ConversationView> Handle(GetConversationByConnectionQuery r, CancellationToken ct)
    {
        MessagingAuthorization.Owner(actor, r.CompanyId);
        return ConversationView.From(await repository.FindByConnectionAsync(r.CompanyId, r.ConnectionId, ct)
            ?? throw new RequestFailure(404, "CONVERSATION_NOT_FOUND"));
    }
}
