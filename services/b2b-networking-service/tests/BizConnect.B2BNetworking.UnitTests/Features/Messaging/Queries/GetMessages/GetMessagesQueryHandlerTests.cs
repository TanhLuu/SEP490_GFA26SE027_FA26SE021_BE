using BizConnect.B2BNetworking.Application.Features.Directory;
using BizConnect.B2BNetworking.Application.Features.Messaging;
using BizConnect.B2BNetworking.Application.Features.Messaging.Queries.GetMessages;
using BizConnect.B2BNetworking.UnitTests.Common;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests.Features.Messaging.Queries.GetMessages;

public sealed class GetMessagesQueryHandlerTests
{
    private readonly MessagingWorld _w = new();

    private Task<PagedResult<MessageView>> List(Guid conversation, int page = 1, int size = 20) =>
        new GetMessagesQueryHandler(_w.Network.Actor, _w.Network.Messaging).Handle(new(_w.Network.A, conversation, page, size), default);

    [Fact]
    public async Task ListsConversationMessages()
    {
        _w.Sent(_w.Network.A);
        _w.Sent(_w.Network.B);

        Assert.Equal(2, (await List(_w.Conversation.ConversationId)).Items.Count);
    }

    [Fact]
    public Task UnknownConversationIsNotFound() => Expect.Failure(() => List(Guid.NewGuid()), "CONVERSATION_NOT_FOUND");

    [Theory]
    [InlineData(0, 20)]
    [InlineData(1, 101)]
    public Task InvalidPageIsRejected(int page, int size) => Expect.Failure(() => List(_w.Conversation.ConversationId, page, size), "INVALID_PAGINATION");
}
