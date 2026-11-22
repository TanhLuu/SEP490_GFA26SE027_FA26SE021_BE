using System.Text.Json;
using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Domain.Entities;
using MediatR;

namespace BizConnect.B2BNetworking.Application.Features.Messaging.Commands.ClearConversationHistory;

/// <summary>Hides earlier messages for the caller only; ClientRequestId makes a repeat return the same result.</summary>
public sealed class ClearConversationHistoryCommandHandler(ICurrentActor actor, IMessagingStore repository, IMessagingUnitOfWork unitOfWork,
    IClock clock) : IRequestHandler<ClearConversationHistoryCommand, ConversationHistoryClearedView>
{
    public Task<ConversationHistoryClearedView> Handle(ClearConversationHistoryCommand r, CancellationToken ct)
    {
        var account = MessagingAuthorization.Owner(actor, r.CompanyId);
        if (r.ClientRequestId == Guid.Empty) throw new RequestFailure(400, "CLIENT_REQUEST_ID_REQUIRED");
        return MessagingExecution.RunAsync(() => unitOfWork.ExecuteAsync(async token =>
        {
            await repository.LockConversationAsync(r.CompanyId, r.ConversationId, token);
            var previous = await repository.GetClearAsync(r.ClientRequestId, token);
            if (previous is not null)
            {
                if (previous.AccountId != account || previous.ConversationId != r.ConversationId)
                    throw new RequestFailure(409, "CONVERSATION_CLEAR_REQUEST_CONFLICT");
                return new ConversationHistoryClearedView(previous.ConversationId, previous.ClearedAt);
            }
            var clear = new ConversationHistoryClear
            {
                RequestId = r.ClientRequestId, ConversationId = r.ConversationId, AccountId = account,
                ThroughSequence = await repository.LatestSequenceAsync(r.ConversationId, token), ClearedAt = clock.UtcNow
            };
            repository.Add(clear);
            return new ConversationHistoryClearedView(clear.ConversationId, clear.ClearedAt);
        }, ct));
    }
}
