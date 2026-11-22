using BizConnect.B2BNetworking.Application.Features.Messaging;
using BizConnect.B2BNetworking.Application.Features.Messaging.Commands.MarkMessageDelivered;
using BizConnect.B2BNetworking.UnitTests.Common;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests.Features.Messaging.Commands.MarkMessageDelivered;

public sealed class MarkMessageDeliveredCommandHandlerTests
{
    private readonly MessagingWorld _w = new();

    private Task<ReceiptView> Deliver(Guid message) =>
        new MarkMessageDeliveredCommandHandler(_w.Actions()).Handle(new(_w.Network.A, _w.Conversation.ConversationId, message), default);

    [Fact]
    public async Task RecipientConfirmsDelivery()
    {
        var receipt = await Deliver(_w.Sent(_w.Network.B).MessageId);

        Assert.Equal((TestData.T0, (DateTimeOffset?)null), (receipt.DeliveredAt, receipt.ReadAt));
        Assert.Single(_w.Network.Messaging.Receipts);
    }

    [Fact]
    public Task SenderCannotConfirmOwnMessage() => Expect.Failure(() => Deliver(_w.Sent(_w.Network.A).MessageId), "MESSAGE_RECIPIENT_REQUIRED");

    [Fact]
    public Task UnknownMessageIsNotFound() => Expect.Failure(() => Deliver(Guid.NewGuid()), "MESSAGE_NOT_FOUND");
}
