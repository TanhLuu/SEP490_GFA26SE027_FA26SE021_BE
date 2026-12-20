using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Application.Features.Messaging;
using BizConnect.B2BNetworking.Application.Features.Messaging.Commands.SendMessage;
using BizConnect.B2BNetworking.Domain.Enums;
using BizConnect.B2BNetworking.UnitTests.Common;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests.Features.Messaging.Commands.SendMessage;

/// <summary>
/// Sending a message requires an active connection/conversation and owner actor, validates content and verified
/// attachments, stores the message with its outbox event, rolls back stored files on failed commits unless they
/// are already referenced, and treats realtime push failure as non-fatal after persistence.
/// </summary>
[Trait("Scope", "Core")]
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

    private sealed class ThrowingWork(bool executeOperation) : IMessagingUnitOfWork
    {
        public async Task<T> ExecuteAsync<T>(Func<CancellationToken, Task<T>> operation, CancellationToken ct)
        {
            if (executeOperation) await operation(ct);
            throw new RequestFailure(500, "COMMIT_UNKNOWN");
        }
    }

    private readonly MessagingWorld _w = new();
    private readonly Realtime _realtime = new();
    private readonly MessagingLimits _limits = new() { MaxAttachments = 2, MaxAttachmentBytes = 100 };

    private Task<MessageView> Send(string type, string? content, params MessageFileUpload[] files)
    {
        var handler = new SendMessageCommandHandler(_w.Network.Actor, _w.Network.Messaging, _w.Network.Work, _w.Files,
            _limits, _realtime, _realtime, _w.Network.Outbox, _w.Network.Clock, _w.Actions());
        return handler.Handle(new(_w.Network.A, _w.Conversation.ConversationId, type, content, files), default);
    }

    private static MessageFileUpload File(int bytes) => new("bao-gia.pdf", new MemoryStream(new byte[bytes]));

    [Trait("Type", "N")]
    [Fact]
    public async Task TextMessageIsStoredAnnouncedAndPushed()
    {
        var view = await Send("TEXT", "Bên em gửi báo giá trong hôm nay");

        var message = Assert.Single(_w.Network.Messaging.Messages);
        Assert.Equal((view.MessageId, "TEXT", "Bên em gửi báo giá trong hôm nay", _w.Network.A, _w.Network.Actor.AccountId),
            (message.MessageId, message.MessageType.ToString(), message.Content, message.SenderCompanyId, message.SenderAccountId));
        Assert.Empty(view.Attachments);
        Assert.Equal("BizConnect.B2BNetworking.B2BMessageSent.v1", Assert.Single(_w.Network.Outbox.Types));
        Assert.Equal(view.MessageId, Assert.Single(_realtime.Published));
        Assert.Empty(_w.Files.Saved);
    }

    [Trait("Type", "N")]
    [Fact]
    public async Task FileMessageIsAttachedWithVerifiedMetadata()
    {
        var view = await Send("FILE", null, File(50));

        var attachment = Assert.Single(view.Attachments);
        Assert.Equal(("bao-gia.pdf", "application/pdf", 50L), (attachment.FileName, attachment.ContentType, attachment.FileSizeBytes));
        Assert.Single(_w.Network.Messaging.Attachments);
        Assert.Single(_w.Files.Saved);
    }

    [Trait("Type", "B")]
    [Fact]
    public async Task AttachmentCountAtLimitIsAccepted()
    {
        var view = await Send("FILE", null, File(10), File(20));

        Assert.Equal(2, view.Attachments.Count);
        Assert.Equal(2, _w.Network.Messaging.Attachments.Count);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task FailedTransactionDeletesUnreferencedAttachment()
    {
        var handler = new SendMessageCommandHandler(_w.Network.Actor, _w.Network.Messaging, new ThrowingWork(false), _w.Files,
            _limits, _realtime, _realtime, _w.Network.Outbox, _w.Network.Clock, _w.Actions());

        await Expect.Failure(() => handler.Handle(new(_w.Network.A, _w.Conversation.ConversationId, "FILE", null, [File(20)]), default),
            "COMMIT_UNKNOWN", 500);

        Assert.Equal(Assert.Single(_w.Files.Saved), Assert.Single(_w.Files.Deleted));
        Assert.Empty(_w.Network.Messaging.Messages);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task ClosedConnectionPreventsSendingMessage()
    {
        _w.Network.Messaging.ConnectionStatus = ConnectionStatus.CLOSED;

        await Expect.Failure(() => Send("TEXT", "Xin chào"), "MESSAGING_RELATIONSHIP_NOT_ACTIVE", 409);

        Assert.Empty(_w.Network.Messaging.Messages);
        Assert.Empty(_w.Network.Outbox.Messages);
    }
}
