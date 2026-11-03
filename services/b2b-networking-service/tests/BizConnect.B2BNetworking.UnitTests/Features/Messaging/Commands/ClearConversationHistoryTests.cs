using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Application.Features.Messaging.Commands.ClearConversationHistory;
using BizConnect.B2BNetworking.UnitTests.Common;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests.Features.Messaging.Commands;

// FN-039-04 Delete the conversation on one's own side
public sealed class ClearConversationHistoryTests
{
    private readonly Guid _a = Guid.NewGuid();

    // Both checks run before the conversation is loaded, so no store is needed.
    private Task Clear(TestActor actor, Guid requestId) =>
        new ClearConversationHistoryCommandHandler(actor, null!, null!, new FixedClock()).Handle(new ClearConversationHistoryCommand(_a, Guid.NewGuid(), requestId), default);

    [Fact, UnitCase("FN-039-04", "UTCID01", "B", Pre = "Owner of A", Input = "empty request id", Return = "Nothing cleared", Exception = "RequestFailure 400 CLIENT_REQUEST_ID_REQUIRED")]
    public Task FN039_04_UTCID01_RequestIdIsRequired() => Expect.Failure(() => Clear(TestActor.Owner(_a), Guid.Empty), "CLIENT_REQUEST_ID_REQUIRED");

    [Fact, UnitCase("FN-039-04", "UTCID02", "A", Pre = "Caller owns company B", Input = "clear A's conversation", Return = "Refused", Exception = "RequestFailure 403")]
    public async Task FN039_04_UTCID02_OnlyOwnSideCanBeCleared() =>
        Assert.Equal(403, (await Assert.ThrowsAsync<RequestFailure>(() => Clear(TestActor.Owner(Guid.NewGuid()), Guid.NewGuid()))).Status);
}
