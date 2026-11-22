using BizConnect.B2BNetworking.Application.Features.Messaging;
using BizConnect.B2BNetworking.Application.Features.Messaging.Commands.SendMessage;
using BizConnect.B2BNetworking.Domain.Enums;
using BizConnect.B2BNetworking.UnitTests.Common;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests.Features.Messaging.Commands.SendMessage;

public sealed class SendMessageCommandHandlerTests
{
    private sealed class Realtime : IRealtimeMessagePublisher, IRealtimeDeliveryDiagnostics
    {
        public bool Broken { get; set; }
        public List<Guid> Published { get; } = [];
        public List<Guid> Failures { get; } = [];
        public Task PublishAsync(MessageView message, CancellationToken ct)
        {
            if (Broken) throw new IOException("hub disconnected");
            Published.Add(message.MessageId);
            return Task.CompletedTask;
        }
        public void Failed(Guid messageId, Guid conversationId) => Failures.Add(messageId);
    }

    private readonly MessagingWorld _w = new();
    private readonly Realtime _realtime = new();
    private readonly MessagingLimits _limits = new() { MaxAttachments = 2, MaxAttachmentBytes = 100 };

    private Task<MessageView> Send(string type, string? content, params MessageFileUpload[] files) =>
        new SendMessageCommandHandler(_w.Network.Actor, _w.Network.Messaging, _w.Network.Work, _w.Files, _limits, _realtime, _realtime,
            _w.Network.Outbox, _w.Network.Clock, _w.Actions()).Handle(new(_w.Network.A, _w.Conversation.ConversationId, type, content, files), default);

    private static MessageFileUpload File(int bytes) => new("bao-gia.pdf", new MemoryStream(new byte[bytes]));

    [Fact]
    public async Task TextIsStoredAnnouncedAndPushed()
    {
        var view = await Send("TEXT", "Bên em gửi báo giá trong hôm nay");

        Assert.Equal(view.MessageId, Assert.Single(_w.Network.Messaging.Messages).MessageId);
        Assert.Equal("BizConnect.B2BNetworking.B2BMessageSent.v1", Assert.Single(_w.Network.Outbox.Types));
        Assert.Equal(view.MessageId, Assert.Single(_realtime.Published));
    }

    [Fact]
    public async Task FileIsAttached()
    {
        var view = await Send("FILE", null, File(50));

        Assert.Equal("bao-gia.pdf", Assert.Single(view.Attachments).FileName);
        Assert.Single(_w.Network.Messaging.Attachments);
    }

    [Fact]
    public async Task FailedPushKeepsMessage()
    {
        _realtime.Broken = true;

        var view = await Send("TEXT", "Xin chào");

        Assert.Single(_w.Network.Messaging.Messages);
        Assert.Equal(view.MessageId, Assert.Single(_realtime.Failures));
    }

    [Fact]
    public async Task OversizedFileIsRemovedFromStorage()
    {
        await Expect.Failure(() => Send("FILE", null, File(101)), "MESSAGE_ATTACHMENT_TOO_LARGE");

        Assert.Single(_w.Files.Deleted);
        Assert.Empty(_w.Network.Messaging.Messages);
    }

    [Fact]
    public async Task TooManyFilesAreRejected()
    {
        await Expect.Failure(() => Send("FILE", null, File(1), File(1), File(1)), "INVALID_MESSAGE_ATTACHMENTS");
        Assert.Empty(_w.Files.Saved);
    }

    [Theory]
    [InlineData("TEXT", " ")]
    [InlineData("VOICE", "xin chào")]
    public Task InvalidMessageIsRejected(string type, string content) => Expect.Failure(() => Send(type, content), "INVALID_MESSAGE");

    [Fact]
    public async Task ClosedConnectionCannotTalk()
    {
        _w.Network.Messaging.ConnectionStatus = ConnectionStatus.CLOSED;

        await Expect.Failure(() => Send("TEXT", "Xin chào"), "MESSAGING_RELATIONSHIP_NOT_ACTIVE");
        Assert.Empty(_w.Network.Outbox.Messages);
    }

    [Fact]
    public Task OtherCompanyCannotSend()
    {
        _w.Network.ActAs(_w.Network.B);
        return Expect.Failure(() => Send("TEXT", "Xin chào"), "PRIVATE_MESSAGE_COMPANY_OWNER_REQUIRED");
    }
}
