using BizConnect.BillingPayment.Application.Finance;
using MediatR;

namespace BizConnect.BillingPayment.Application.Features.FinancialLifecycle.Queries.Receipt;

public sealed class ReceiptQueryHandler(ReceiptService service)
    : IRequestHandler<ReceiptQuery, ReceiptView>
{
    public Task<ReceiptView> Handle(ReceiptQuery request, CancellationToken cancellationToken) =>
        service.GetAsync(request.Id, cancellationToken);
}
