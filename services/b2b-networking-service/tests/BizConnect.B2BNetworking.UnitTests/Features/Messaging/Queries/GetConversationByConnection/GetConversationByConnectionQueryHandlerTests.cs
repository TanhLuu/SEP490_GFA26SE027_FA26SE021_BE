using BizConnect.B2BNetworking.Application.Features.Messaging;
using BizConnect.B2BNetworking.Application.Features.Messaging.Queries.GetConversationByConnection;
using BizConnect.B2BNetworking.UnitTests.Common;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests.Features.Messaging.Queries.GetConversationByConnection;

public sealed class GetConversationByConnectionQueryHandlerTests
{
    private readonly MessagingWorld _w = new();

    private Task<ConversationView> Get(Guid connection) =>
        new GetConversationByConnectionQueryHandler(_w.Network.Actor, _w.Network.Messaging).Handle(new(_w.Network.A, connection), default);

    [Fact]
    public async Task FindsConversationOfConnection() =>
        Assert.Equal(_w.Conversation.ConversationId, (await Get(_w.Conversation.ConnectionId)).ConversationId);

    [Fact]
    public Task ConnectionWithoutConversationIsNotFound() => Expect.Failure(() => Get(Guid.NewGuid()), "CONVERSATION_NOT_FOUND");
}
