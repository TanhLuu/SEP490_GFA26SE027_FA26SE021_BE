using BizConnect.CommunityEvent.Domain;
using BizConnect.CommunityEvent.Application.Common;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Events.Commands.HandleEventFeeInvoiceRejected;

// Trusted integration ingress only; never mapped to a public controller.
public sealed record HandleEventFeeInvoiceRejectedCommand(EventFeeNotice Notice) : IRequest;

public sealed class HandleEventFeeInvoiceRejectedCommandHandler(EventFeeInboxProcessor inbox, TimeProvider clock) : IRequestHandler<HandleEventFeeInvoiceRejectedCommand>
{
    public Task Handle(HandleEventFeeInvoiceRejectedCommand message, CancellationToken ct)
    {
        var notice = message.Notice;
        return inbox.ProcessAsync(notice, "EventFeeInvoiceRejected", (e, registration) =>
        {
            if (registration.BillingInvoiceId is not null || registration.Status is not (EventRegistrationStatus.PENDING_PAYMENT or EventRegistrationStatus.CANCELLED)) throw new ConflictException();
            registration.CancelFailedPayment(clock.GetUtcNow());
            return Task.CompletedTask;
        }, ct);
    }
}
