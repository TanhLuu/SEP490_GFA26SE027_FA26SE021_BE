using BizConnect.B2BNetworking.Application.Features.Messaging;
using BizConnect.B2BNetworking.Application.Features.Messaging.Queries.GetConversation;
using BizConnect.B2BNetworking.UnitTests.Common;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests.Features.Messaging.Queries.GetConversation;

public sealed class GetConversationQueryHandlerTests
{
    private readonly MessagingWorld _w = new();

    private Task<ConversationView> Get(Guid conversation, Guid? company = null) =>
        new GetConversationQueryHandler(_w.Network.Actor, _w.Network.Messaging).Handle(new(company ?? _w.Network.A, conversation), default);

    [Fact]
    public async Task ParticipantOpensConversation() =>
        Assert.Equal("ACTIVE", (await Get(_w.Conversation.ConversationId)).Status);
}
