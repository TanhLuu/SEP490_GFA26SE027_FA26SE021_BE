using BizConnect.B2BNetworking.Application.Features.Messaging;
using BizConnect.B2BNetworking.Domain.Entities;
using BizConnect.B2BNetworking.Domain.Enums;
using BizConnect.B2BNetworking.Domain.Rules;

namespace BizConnect.B2BNetworking.UnitTests.Common;

/// <summary>A and B connected, with an open conversation; A's owner is the caller.</summary>
public sealed class MessagingWorld
{
    public readonly NetworkWorld Network = new();
    public readonly Conversation Conversation;
    public readonly AttachmentFiles Files = new();

    public MessagingWorld()
    {
        var connection = Network.Connection(ConnectionStatus.CONNECTED);
        Conversation = ConversationRules.Open(connection, Network.A, TestData.T0);
        Network.Messaging.Conversations.Add(Conversation);
    }

    public MessagingActions Actions() => new(Network.Actor, Network.Messaging, Network.Work, Network.Clock);

    /// <summary>A text message sent by <paramref name="company"/> at T0.</summary>
    public Message Sent(Guid company, string text = "Chào anh, bên em cần báo giá thùng carton")
    {
        var message = MessageRules.Send(Conversation.ConversationId, Guid.NewGuid(), company, "TEXT", text, 0, 10_000, TestData.T0);
        Network.Messaging.Messages.Add(message);
        return message;
    }
}

/// <summary>Private attachment storage: accepts any upload, reports its real size, records deletions.</summary>
public sealed class AttachmentFiles : IPrivateMessageAttachmentStore
{
    public readonly List<VerifiedAttachment> Saved = new();
    public readonly List<VerifiedAttachment> Deleted = new();

    public Task<VerifiedAttachment> SaveAsync(MessageFileUpload upload, CancellationToken ct)
    {
        var file = new VerifiedAttachment(upload.FileName, "messages/" + Guid.NewGuid().ToString("N"), "application/pdf", upload.Content.Length, new string('a', 64));
        Saved.Add(file);
        return Task.FromResult(file);
    }
    public Task<Stream> OpenAsync(VerifiedAttachment file, CancellationToken ct) => Task.FromResult<Stream>(new MemoryStream([1, 2, 3]));
    public Task DeleteAsync(VerifiedAttachment file) { Deleted.Add(file); return Task.CompletedTask; }
}
