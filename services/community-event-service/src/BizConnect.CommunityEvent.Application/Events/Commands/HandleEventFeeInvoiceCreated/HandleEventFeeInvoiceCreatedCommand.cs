using MediatR;

namespace BizConnect.CommunityEvent.Application.Events.Commands.HandleEventFeeInvoiceCreated;

// Trusted integration ingress only; never mapped to a public controller.
public sealed record HandleEventFeeInvoiceCreatedCommand(EventFeeNotice Notice) : IRequest;

public sealed class HandleEventFeeInvoiceCreatedCommandHandler(EventFeeInboxProcessor inbox) : IRequestHandler<HandleEventFeeInvoiceCreatedCommand>
{
    public Task Handle(HandleEventFeeInvoiceCreatedCommand message, CancellationToken ct)
    {
        var notice = message.Notice;
        return inbox.ProcessAsync(notice, "EventFeeInvoiceCreated", (e, registration) =>
        {
            registration.RecordInvoice(notice.BillingInvoiceId!.Value);
            return Task.CompletedTask;
        }, ct);
    }
}
