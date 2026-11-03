using BizConnect.B2BNetworking.Application.Common;
using MediatR;

namespace BizConnect.B2BNetworking.Application.Features.Messaging.Queries.GetConversation;

public sealed class GetConversationQueryHandler(ICurrentActor actor, IMessagingStore repository) : IRequestHandler<GetConversationQuery, ConversationView>
{
    public async Task<ConversationView> Handle(GetConversationQuery r, CancellationToken ct)
    {
        MessagingAuthorization.Owner(actor, r.CompanyId);
        return ConversationView.From(await repository.GetConversationAsync(r.CompanyId, r.ConversationId, ct)
            ?? throw new RequestFailure(404, "CONVERSATION_NOT_FOUND"));
    }
}
