using MediatR;

namespace BizConnect.B2BNetworking.Application.Features.Messaging.Commands.MarkMessageDelivered;

public sealed class MarkMessageDeliveredCommandHandler(MessagingActions m) : IRequestHandler<MarkMessageDeliveredCommand, ReceiptView>
{
    public Task<ReceiptView> Handle(MarkMessageDeliveredCommand r, CancellationToken ct) => m.AcknowledgeAsync(r.CompanyId, r.ConversationId, r.MessageId, false, ct);
}
