using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Application.Features.Messaging;
using BizConnect.B2BNetworking.Application.Features.Messaging.Commands.ClearConversationHistory;
using BizConnect.B2BNetworking.UnitTests.Common;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests.Features.Messaging.Commands;

// FN-039-04 Delete the conversation on one's own side
public sealed class ClearConversationHistoryTests
{
    private readonly Guid _a = Guid.NewGuid();

    private readonly MessagingStore _store = new();
    private readonly Guid _conversation = Guid.NewGuid();

    private Task<ConversationHistoryClearedView> Clear(TestActor actor, Guid requestId) =>
        new ClearConversationHistoryCommandHandler(actor, _store, new UnitOfWork(), new FixedClock()).Handle(new ClearConversationHistoryCommand(_a, _conversation, requestId), default);

    [Fact, UnitCase("FN-039-04", "UTCID01", "N", Pre = "Owner of A in a conversation", Input = "clear history with request id R, then repeat R",
        Return = "History hidden for the caller only from now; repeat returns the same result without a second clear", Exception = "None")]
    public async Task FN039_04_UTCID01_ClearsOwnSideOnce()
    {
        var owner = TestActor.Owner(_a);
        var request = Guid.NewGuid();

        var first = await Clear(owner, request);
        var again = await Clear(owner, request);

        var clear = Assert.Single(_store.Clears);
        Assert.Equal((_conversation, TestData.T0), (first.ConversationId, first.ClearedAt));
        Assert.Equal(first, again);
        Assert.Equal(owner.AccountId, clear.AccountId);
    }

    [Fact, UnitCase("FN-039-04", "UTCID02", "A", Pre = "Caller owns company B", Input = "clear A's conversation", Return = "Refused", Exception = "RequestFailure 403")]
    public async Task FN039_04_UTCID02_OnlyOwnSideCanBeCleared() =>
        Assert.Equal(403, (await Assert.ThrowsAsync<RequestFailure>(() => Clear(TestActor.Owner(Guid.NewGuid()), Guid.NewGuid()))).Status);
}
