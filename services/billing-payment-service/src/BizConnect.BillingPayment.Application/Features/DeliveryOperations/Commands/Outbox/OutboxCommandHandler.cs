using BizConnect.BillingPayment.Application.Delivery;
using MediatR;

namespace BizConnect.BillingPayment.Application.Features.DeliveryOperations.Commands.Outbox;

public sealed class OutboxCommandHandler(IEventRecovery service)
    : IRequestHandler<OutboxCommand, Unit>
{
    public async Task<Unit> Handle(OutboxCommand request, CancellationToken cancellationToken)
    {
        await service.RetryOutboxAsync(request.Id, cancellationToken);
        return Unit.Value;
    }
}
