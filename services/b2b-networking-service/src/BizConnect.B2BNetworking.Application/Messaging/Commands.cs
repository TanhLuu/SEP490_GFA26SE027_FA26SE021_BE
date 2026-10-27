using System.Text.Json;
using BizConnect.B2BNetworking.Domain;
using BizConnect.B2BNetworking.Application.Networking;
using MediatR;

namespace BizConnect.B2BNetworking.Application.Messaging;

public sealed record OpenConversationCommand(Guid CompanyId, Guid ConnectionId) : IRequest<ConversationView>;
public sealed record ClearConversationHistoryCommand(Guid CompanyId, Guid ConversationId, Guid ClientRequestId) : IRequest<ConversationHistoryClearedView>;
public sealed record SendMessageCommand(Guid CompanyId, Guid ConversationId, string MessageType, string? Content,
    IReadOnlyList<MessageFileUpload>? Files = null) : IRequest<MessageView>;
public sealed record MarkMessageDeliveredCommand(Guid CompanyId, Guid ConversationId, Guid MessageId) : IRequest<ReceiptView>;
public sealed record MarkMessageReadCommand(Guid CompanyId, Guid ConversationId, Guid MessageId) : IRequest<ReceiptView>;

public sealed class MessagingMutations(ICurrentActor actor, IMessagingRepository repository, INetworkingRepository networking,
    IMessagingUnitOfWork unitOfWork, IPrivateMessageAttachmentStore store, MessagingLimits limits,
    IRealtimeMessagePublisher realtime, IRealtimeDeliveryDiagnostics diagnostics, IOutboxRepository outbox, IClock clock)
{
    public Task<ConversationView> OpenAsync(OpenConversationCommand r, CancellationToken ct)
    {
        MessagingAuthorization.Owner(actor, r.CompanyId);
        return MessagingExecution.RunAsync(() => unitOfWork.ExecuteAsync(async token =>
        {
            var parent = await networking.GetConnectionAsync(r.CompanyId, r.ConnectionId, token)
                ?? throw new RequestFailure(404, "CONNECTION_NOT_FOUND");
            if (parent.Status != ConnectionStatus.CONNECTED) throw new RequestFailure(409, "CONNECTION_NOT_CONNECTED");
            var existing = await repository.FindByConnectionAsync(r.CompanyId, parent.ConnectionId, token);
            if (existing is not null) { existing.Reopen(parent); return ConversationView.From(existing); }
            var c = Conversation.Open(parent, r.CompanyId, clock.UtcNow); repository.Add(c);
            return ConversationView.From(c);
        }, ct));
    }
    public Task<MessageView> SendAsync(SendMessageCommand r, CancellationToken ct) => MessagingExecution.RunAsync(async () =>
    {
        var account = MessagingAuthorization.Owner(actor, r.CompanyId);
        var uploads = r.Files ?? [];
        if (uploads.Count > limits.MaxAttachments)
            throw new RequestFailure(400, "INVALID_MESSAGE_ATTACHMENTS");
        _ = Message.Send(r.ConversationId, account, r.CompanyId, r.MessageType, r.Content,
            uploads.Count, limits.MaxContentCharacters, clock.UtcNow);
        await LiveAsync(r.CompanyId, r.ConversationId, ct);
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
                _ = MessageAttachment.Create(Guid.NewGuid(), file);
            }
            result = await unitOfWork.ExecuteAsync(async token =>
            {
                await repository.LockConversationAsync(r.CompanyId, r.ConversationId, token);
                var conversation = await LiveAsync(r.CompanyId, r.ConversationId, token); // Recheck local state after external verifier.
                var message = Message.Send(r.ConversationId, account, r.CompanyId, r.MessageType, r.Content,
                    verified.Count, limits.MaxContentCharacters, clock.UtcNow);
                repository.Add(message);
                var files = verified.Select(x => MessageAttachment.Create(message.MessageId, x)).ToArray();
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
    private async Task<Conversation> LiveAsync(Guid company, Guid id, CancellationToken ct)
    {
        var current = await repository.GetRelationshipAsync(company, id, ct) ?? throw new RequestFailure(404, "CONVERSATION_NOT_FOUND");
        var c = current.Conversation;
        if (c.CompanyAId != current.ParentCompanyAId || c.CompanyBId != current.ParentCompanyBId)
            throw new RequestFailure(409, "CONVERSATION_PAIR_MISMATCH");
        MessagingPolicy.RequireLive(c.Status, current.ConnectionStatus);
        return c;
    }
    public Task<ReceiptView> AcknowledgeAsync(Guid company, Guid conversation, Guid messageId, bool read, CancellationToken ct)
    {
        var account = MessagingAuthorization.Owner(actor, company);
        return MessagingExecution.RunAsync(() => unitOfWork.ExecuteAsync(async token =>
        {
            _ = await repository.GetConversationAsync(company, conversation, token) ?? throw new RequestFailure(404, "CONVERSATION_NOT_FOUND");
            var message = await repository.GetMessageAsync(conversation, messageId, account, token) ?? throw new RequestFailure(404, "MESSAGE_NOT_FOUND");
            if (message.SenderCompanyId == company) throw new RequestFailure(403, "MESSAGE_RECIPIENT_REQUIRED");
            var receipt = await repository.GetReceiptAsync(messageId, account, token);
            if (receipt is null) { receipt = MessageReceipt.Create(messageId, account); repository.Add(receipt); }
            receipt.Acknowledge(read, clock.UtcNow);
            return new ReceiptView(receipt.DeliveredAt, receipt.ReadAt);
        }, ct));
    }

    public Task<ConversationHistoryClearedView> ClearAsync(ClearConversationHistoryCommand r, CancellationToken ct)
    {
        var account = MessagingAuthorization.Owner(actor, r.CompanyId);
        if (r.ClientRequestId == Guid.Empty) throw new RequestFailure(400, "CLIENT_REQUEST_ID_REQUIRED");
        return MessagingExecution.RunAsync(() => unitOfWork.ExecuteAsync(async token =>
        {
            await repository.LockConversationAsync(r.CompanyId, r.ConversationId, token);
            var previous = await repository.GetClearAsync(r.ClientRequestId, token);
            if (previous is not null)
            {
                if (previous.AccountId != account || previous.ConversationId != r.ConversationId)
                    throw new RequestFailure(409, "CONVERSATION_CLEAR_REQUEST_CONFLICT");
                return new ConversationHistoryClearedView(previous.ConversationId, previous.ClearedAt);
            }
            var clear = new ConversationHistoryClear
            {
                RequestId = r.ClientRequestId, ConversationId = r.ConversationId, AccountId = account,
                ThroughSequence = await repository.LatestSequenceAsync(r.ConversationId, token), ClearedAt = clock.UtcNow
            };
            repository.Add(clear);
            return new ConversationHistoryClearedView(clear.ConversationId, clear.ClearedAt);
        }, ct));
    }
}
