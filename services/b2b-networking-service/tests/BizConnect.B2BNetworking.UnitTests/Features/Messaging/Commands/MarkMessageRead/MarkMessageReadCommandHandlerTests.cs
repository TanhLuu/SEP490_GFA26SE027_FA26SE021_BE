using BizConnect.B2BNetworking.Application.Features.Messaging;
using BizConnect.B2BNetworking.Application.Features.Messaging.Commands.MarkMessageRead;
using BizConnect.B2BNetworking.UnitTests.Common;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests.Features.Messaging.Commands.MarkMessageRead;

public sealed class MarkMessageReadCommandHandlerTests
{
    private readonly MessagingWorld _w = new();

    private Task<ReceiptView> Read(Guid conversation, Guid message) =>
        new MarkMessageReadCommandHandler(_w.Actions()).Handle(new(_w.Network.A, conversation, message), default);

    [Fact]
    public async Task RecipientReadsMessage()
    {
        var receipt = await Read(_w.Conversation.ConversationId, _w.Sent(_w.Network.B).MessageId);

        Assert.Equal(TestData.T0, receipt.ReadAt);
        Assert.NotNull(receipt.DeliveredAt);
    }

    [Fact]
    public Task UnknownConversationIsNotFound() => Expect.Failure(() => Read(Guid.NewGuid(), _w.Sent(_w.Network.B).MessageId), "CONVERSATION_NOT_FOUND");
}
