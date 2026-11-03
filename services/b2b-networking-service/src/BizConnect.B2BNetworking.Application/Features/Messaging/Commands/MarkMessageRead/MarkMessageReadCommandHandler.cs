using MediatR;

namespace BizConnect.B2BNetworking.Application.Features.Messaging.Commands.MarkMessageRead;

public sealed class MarkMessageReadCommandHandler(MessagingActions m) : IRequestHandler<MarkMessageReadCommand, ReceiptView>
{
    public Task<ReceiptView> Handle(MarkMessageReadCommand r, CancellationToken ct) => m.AcknowledgeAsync(r.CompanyId, r.ConversationId, r.MessageId, true, ct);
}
