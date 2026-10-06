using BizConnect.BillingPayment.Application.Payments;
using MediatR;

namespace BizConnect.BillingPayment.Application.Features.Payments.Commands.Create;

public sealed class CreateCommandHandler(PaymentService service)
    : IRequestHandler<CreateCommand, PaymentLaunch>
{
    public Task<PaymentLaunch> Handle(CreateCommand request, CancellationToken cancellationToken) =>
        service.CreateAsync(request.InvoiceId, request.Request, cancellationToken);
}
