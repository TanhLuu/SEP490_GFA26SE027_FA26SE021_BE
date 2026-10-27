using BizConnect.CommunityEvent.Domain;
using BizConnect.CommunityEvent.Application.Common;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Events.Commands.HandleEventFeePaymentVerified;

// Trusted integration ingress only; never mapped to a public controller.
public sealed record HandleEventFeePaymentVerifiedCommand(EventFeeNotice Notice) : IRequest;

public sealed class HandleEventFeePaymentVerifiedCommandHandler(EventFeeInboxProcessor inbox, IEventRepository repository) : IRequestHandler<HandleEventFeePaymentVerifiedCommand>
{
    public Task Handle(HandleEventFeePaymentVerifiedCommand message, CancellationToken ct)
    {
        var notice = message.Notice;
        return inbox.ProcessAsync(notice, "EventFeePaymentVerified", async (e, registration) =>
        {
            // Late payment is retained for reconciliation, never revives a cancelled registration/event.
            if (registration.BillingInvoiceId != notice.BillingInvoiceId) throw new ConflictException();
            if (registration.Status != EventRegistrationStatus.CANCELLED && e.Status != EventStatus.CANCELLED)
                registration.ConfirmVerifiedPayment(e, notice.BillingInvoiceId!.Value, await repository.OccupiedAsync(e.EventId, ct));
        }, ct);
    }
}
