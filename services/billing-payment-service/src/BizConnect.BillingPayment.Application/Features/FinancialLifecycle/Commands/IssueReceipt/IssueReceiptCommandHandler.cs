using BizConnect.BillingPayment.Application.Finance;
using MediatR;

namespace BizConnect.BillingPayment.Application.Features.FinancialLifecycle.Commands.IssueReceipt;

public sealed class IssueReceiptCommandHandler(ReceiptService service)
    : IRequestHandler<IssueReceiptCommand, ReceiptView>
{
    public Task<ReceiptView> Handle(IssueReceiptCommand request, CancellationToken cancellationToken) =>
        service.IssueAsync(request.InvoiceId, request.TransactionId, cancellationToken);
}
