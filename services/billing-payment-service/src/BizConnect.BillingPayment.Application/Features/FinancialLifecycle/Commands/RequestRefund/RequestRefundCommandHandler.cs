using BizConnect.BillingPayment.Application.Finance;
using MediatR;

namespace BizConnect.BillingPayment.Application.Features.FinancialLifecycle.Commands.RequestRefund;

public sealed class RequestRefundCommandHandler(RefundService service)
    : IRequestHandler<RequestRefundCommand, RefundView>
{
    public Task<RefundView> Handle(RequestRefundCommand request, CancellationToken cancellationToken) =>
        service.RequestAsync(request.InvoiceId, request.TransactionId, request.Request, cancellationToken);
}
