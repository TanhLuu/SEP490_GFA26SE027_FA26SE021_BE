using BizConnect.BillingPayment.Application.Delivery;
using MediatR;

namespace BizConnect.BillingPayment.Application.Features.DeliveryOperations.Commands.Inbox;

public sealed class InboxCommandHandler(IEventRecovery service)
    : IRequestHandler<InboxCommand, Unit>
{
    public async Task<Unit> Handle(InboxCommand request, CancellationToken cancellationToken)
    {
        await service.RetryInboxAsync(request.Id, cancellationToken);
        return Unit.Value;
    }
}
