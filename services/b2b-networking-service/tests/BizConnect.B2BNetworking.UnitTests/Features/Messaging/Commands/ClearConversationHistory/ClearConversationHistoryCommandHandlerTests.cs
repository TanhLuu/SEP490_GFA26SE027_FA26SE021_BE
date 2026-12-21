using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Application.Features.Messaging;
using BizConnect.B2BNetworking.Application.Features.Messaging.Commands.ClearConversationHistory;
using BizConnect.B2BNetworking.UnitTests.Common;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests.Features.Messaging.Commands.ClearConversationHistory;

/// <summary>
/// Clearing conversation history is owner-only, scoped to the caller's account and conversation, and
/// idempotent by client request id: replay returns the same clear record, while reusing that id for another
/// account or conversation is a conflict. No messages are deleted from the other participant's view.
/// </summary>
[Trait("Scope", "Core")]
public sealed class ClearConversationHistoryCommandHandlerTests
{
    private readonly MessagingWorld _w = new();

    private Task<ConversationHistoryClearedView> Clear(TestActor? actor = null, Guid? requestId = null,
        Guid? conversation = null) =>
        new ClearConversationHistoryCommandHandler(actor ?? _w.Network.Actor, _w.Network.Messaging, _w.Network.Work, _w.Network.Clock)
            .Handle(new ClearConversationHistoryCommand(_w.Network.A, conversation ?? _w.Conversation.ConversationId,
                requestId ?? Guid.NewGuid()), default);

    [Trait("Type", "N")]
    [Fact]
    public async Task ClearsOwnSideThroughLatestSequenceOnce()
    {
        _w.Sent(_w.Network.B);
        _w.SentBy(_w.Network.A, _w.Network.Actor.AccountId!.Value);
        var request = Guid.NewGuid();

        var first = await Clear(requestId: request);
        var replay = await Clear(requestId: request);

        Assert.Equal((_w.Conversation.ConversationId, TestData.T0), (first.ConversationId, first.ClearedAt));
        Assert.Equal(first, replay);
        var clear = Assert.Single(_w.Network.Messaging.Clears);
        Assert.Equal((request, _w.Conversation.ConversationId, _w.Network.Actor.AccountId, 2L),
            (clear.RequestId, clear.ConversationId, clear.AccountId, clear.ThroughSequence));
        Assert.Equal(2, _w.Network.Messaging.Messages.Count);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task ReusingRequestIdForAnotherAccountConflicts()
    {
        var request = Guid.NewGuid();
        await Clear(requestId: request);
        var otherOwner = new TestActor { AccountId = Guid.NewGuid(), CompanyId = _w.Network.A };

        await Expect.Failure(() => Clear(actor: otherOwner, requestId: request), "CONVERSATION_CLEAR_REQUEST_CONFLICT", 409);

        Assert.Single(_w.Network.Messaging.Clears);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task OwnerOfAnotherCompanyCannotClearConversation()
    {
        await Expect.Failure(() => Clear(actor: TestActor.Owner(_w.Network.B)), "PRIVATE_MESSAGE_COMPANY_OWNER_REQUIRED", 403);

        Assert.Empty(_w.Network.Messaging.Clears);
    }
}
