using MediatR;
namespace BizConnect.B2BNetworking.Application.Messaging;

public sealed class ClearConversationHistoryHandler(MessagingMutations m) : IRequestHandler<ClearConversationHistoryCommand, ConversationHistoryClearedView>
{
    public Task<ConversationHistoryClearedView> Handle(ClearConversationHistoryCommand r, CancellationToken ct) => m.ClearAsync(r, ct);
}

public sealed class OpenConversationHandler(MessagingMutations m) : IRequestHandler<OpenConversationCommand, ConversationView>
{
    public Task<ConversationView> Handle(OpenConversationCommand r, CancellationToken ct) => m.OpenAsync(r, ct);
}
public sealed class SendMessageHandler(MessagingMutations m) : IRequestHandler<SendMessageCommand, MessageView>
{
    public Task<MessageView> Handle(SendMessageCommand r, CancellationToken ct) => m.SendAsync(r, ct);
}
public sealed class MarkMessageDeliveredHandler(MessagingMutations m) : IRequestHandler<MarkMessageDeliveredCommand, ReceiptView>
{
    public Task<ReceiptView> Handle(MarkMessageDeliveredCommand r, CancellationToken ct) => m.AcknowledgeAsync(r.CompanyId, r.ConversationId, r.MessageId, false, ct);
}
public sealed class MarkMessageReadHandler(MessagingMutations m) : IRequestHandler<MarkMessageReadCommand, ReceiptView>
{
    public Task<ReceiptView> Handle(MarkMessageReadCommand r, CancellationToken ct) => m.AcknowledgeAsync(r.CompanyId, r.ConversationId, r.MessageId, true, ct);
}

