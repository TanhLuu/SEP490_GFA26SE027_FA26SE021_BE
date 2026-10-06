using BizConnect.BillingPayment.Application.Payments;
using MediatR;

namespace BizConnect.BillingPayment.Application.Features.Payments.Commands.Refresh;

public sealed class RefreshCommandHandler(PaymentService service)
    : IRequestHandler<RefreshCommand, PaymentIntentView>
{
    public Task<PaymentIntentView> Handle(RefreshCommand request, CancellationToken cancellationToken) =>
        service.RefreshAsync(request.Id, cancellationToken);
}
