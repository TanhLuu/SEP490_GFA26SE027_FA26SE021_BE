using System.Text.Json;
using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Domain.Entities;
using BizConnect.B2BNetworking.Domain.Enums;
using BizConnect.B2BNetworking.Domain.Rules;
using MediatR;

namespace BizConnect.B2BNetworking.Application.Features.Messaging.Commands.SendMessage;

/// <summary>Stores a message and its verified attachments, then pushes it in real time; a failed push never undoes the message.</summary>
public sealed class SendMessageCommandHandler(ICurrentActor actor, IMessagingStore repository, IMessagingUnitOfWork unitOfWork,
    IPrivateMessageAttachmentStore store, MessagingLimits limits, IRealtimeMessagePublisher realtime, IRealtimeDeliveryDiagnostics diagnostics,
    IOutboxStore outbox, IClock clock, MessagingActions messaging) : IRequestHandler<SendMessageCommand, MessageView>
{
    public Task<MessageView> Handle(SendMessageCommand r, CancellationToken ct) => MessagingExecution.RunAsync(async () =>
    {
        var account = MessagingAuthorization.Owner(actor, r.CompanyId);
        var uploads = r.Files ?? [];
        if (uploads.Count > limits.MaxAttachments)
            throw new RequestFailure(400, "INVALID_MESSAGE_ATTACHMENTS");
        _ = MessageRules.Send(r.ConversationId, account, r.CompanyId, r.MessageType, r.Content,
            uploads.Count, limits.MaxContentCharacters, clock.UtcNow);
        await messaging.LiveAsync(r.CompanyId, r.ConversationId, ct);
        var verified = new List<VerifiedAttachment>();
        MessageView result;
        try
        {
            foreach (var upload in uploads)
            {
                var file = await store.SaveAsync(upload, ct);
                verified.Add(file);
                if (file.FileSizeBytes > limits.MaxAttachmentBytes)
                    throw new RequestFailure(413, "MESSAGE_ATTACHMENT_TOO_LARGE");
                _ = MessageAttachmentRules.Create(Guid.NewGuid(), file);
            }
            result = await unitOfWork.ExecuteAsync(async token =>
            {
                await repository.LockConversationAsync(r.CompanyId, r.ConversationId, token);
                var conversation = await messaging.LiveAsync(r.CompanyId, r.ConversationId, token); // Recheck local state after external verifier.
                var message = MessageRules.Send(r.ConversationId, account, r.CompanyId, r.MessageType, r.Content,
                    verified.Count, limits.MaxContentCharacters, clock.UtcNow);
                repository.Add(message);
                var files = verified.Select(x => MessageAttachmentRules.Create(message.MessageId, x)).ToArray();
                foreach (var file in files) repository.Add(file);
                await outbox.AddAsync(new OutboxMessage
                {
                    EventId = Guid.NewGuid(),
                    EventType = "BizConnect.B2BNetworking.B2BMessageSent.v1",
                    AggregateType = "Message",
                    AggregateId = message.MessageId,
                    PayloadVersion = 1,
                    Status = OutboxStatus.PENDING,
                    OccurredAt = message.SentAt,
                    Payload = JsonSerializer.Serialize(new MessageSentV1(message.MessageId,
                        message.ConversationId, message.SenderCompanyId,
                        conversation.CompanyAId == r.CompanyId ? conversation.CompanyBId : conversation.CompanyAId, message.SentAt))
                }, token);
                return MessageView.From(message, files.Select(AttachmentView.From).ToArray());
            }, ct);
        }
        catch
        {
            // No upload remains after a failed message/transaction, including a block during storage I/O.
            foreach (var file in verified)
            {
                // A lost commit acknowledgement must not delete a successfully persisted message's file.
                bool referenced;
                try { referenced = await repository.IsAttachmentStoredAsync(file.ObjectKey, CancellationToken.None); }
                catch { continue; } // Keep content when the commit outcome cannot be verified.
                if (!referenced) await store.DeleteAsync(file);
            }
            throw;
        }
        // Commit is authoritative; a push error, including disconnect/cancellation, never changes successful persistence.
        try { await realtime.PublishAsync(result, ct); }
        catch (Exception) { diagnostics.Failed(result.MessageId, result.ConversationId); }
        return result;
    });
}
