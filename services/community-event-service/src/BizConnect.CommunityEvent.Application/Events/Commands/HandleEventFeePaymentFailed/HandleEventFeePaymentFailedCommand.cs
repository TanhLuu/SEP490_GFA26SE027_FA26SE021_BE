using BizConnect.CommunityEvent.Application.Common;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Events.Commands.HandleEventFeePaymentFailed;

// Trusted integration ingress only; never mapped to a public controller.
public sealed record HandleEventFeePaymentFailedCommand(EventFeeNotice Notice) : IRequest;

public sealed class HandleEventFeePaymentFailedCommandHandler(EventFeeInboxProcessor inbox, TimeProvider clock) : IRequestHandler<HandleEventFeePaymentFailedCommand>
{
    public Task Handle(HandleEventFeePaymentFailedCommand message, CancellationToken ct)
    {
        var notice = message.Notice;
        return inbox.ProcessAsync(notice, "EventFeePaymentFailed", (e, registration) =>
        {
            if (registration.BillingInvoiceId != notice.BillingInvoiceId) throw new ConflictException();
            registration.CancelFailedPayment(clock.GetUtcNow());
            return Task.CompletedTask;
        }, ct);
    }
}
