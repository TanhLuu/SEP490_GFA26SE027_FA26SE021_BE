using BizConnect.B2BNetworking.Application.Common;
using System.Text.Json;
using BizConnect.B2BNetworking.Domain.Entities;
using BizConnect.B2BNetworking.Domain.Rules;
using BizConnect.B2BNetworking.Domain.Enums;
using MediatR;

namespace BizConnect.B2BNetworking.Application.Features.Messaging;

/// <summary>Steps the messaging use cases share: loading a live conversation and acknowledging a message.</summary>
public sealed class MessagingActions(ICurrentActor actor, IMessagingStore repository, IMessagingUnitOfWork unitOfWork, IClock clock)
{
    public async Task<Conversation> LiveAsync(Guid company, Guid id, CancellationToken ct)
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
            if (receipt is null) { receipt = MessageReceiptRules.Create(messageId, account); repository.Add(receipt); }
            receipt.Acknowledge(read, clock.UtcNow);
            return new ReceiptView(receipt.DeliveredAt, receipt.ReadAt);
        }, ct));
    }
}
