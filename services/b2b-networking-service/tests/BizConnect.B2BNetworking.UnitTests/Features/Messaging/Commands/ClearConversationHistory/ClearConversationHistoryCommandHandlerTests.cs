using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Application.Features.Messaging.Commands.ClearConversationHistory;
using BizConnect.B2BNetworking.Application.Features.Messaging;
using BizConnect.B2BNetworking.UnitTests.Common;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests.Features.Messaging.Commands.ClearConversationHistory;

public sealed class ClearConversationHistoryCommandHandlerTests
{
    private readonly Guid _a = Guid.NewGuid();

    private readonly MessagingStore _store = new();
    private readonly Guid _conversation = Guid.NewGuid();

    private Task<ConversationHistoryClearedView> Clear(TestActor actor, Guid requestId) =>
        new ClearConversationHistoryCommandHandler(actor, _store, new UnitOfWork(), new FixedClock()).Handle(new ClearConversationHistoryCommand(_a, _conversation, requestId), default);

    [Fact]
    public async Task ClearsOwnSideOnce()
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

    [Fact]
    public async Task OnlyOwnSideCanBeCleared() =>
        Assert.Equal(403, (await Assert.ThrowsAsync<RequestFailure>(() => Clear(TestActor.Owner(Guid.NewGuid()), Guid.NewGuid()))).Status);
}
