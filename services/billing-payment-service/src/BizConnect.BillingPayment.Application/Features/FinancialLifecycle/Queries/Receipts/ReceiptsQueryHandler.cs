using BizConnect.BillingPayment.Application.Finance;
using MediatR;

namespace BizConnect.BillingPayment.Application.Features.FinancialLifecycle.Queries.Receipts;

public sealed class ReceiptsQueryHandler(ReceiptService service)
    : IRequestHandler<ReceiptsQuery, IReadOnlyList<ReceiptView>>
{
    public Task<IReadOnlyList<ReceiptView>> Handle(ReceiptsQuery request, CancellationToken cancellationToken) =>
        service.ListAsync(request.InvoiceId, cancellationToken);
}
