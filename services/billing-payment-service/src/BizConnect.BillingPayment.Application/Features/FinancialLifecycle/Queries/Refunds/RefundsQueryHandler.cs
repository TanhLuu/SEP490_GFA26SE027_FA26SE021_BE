using BizConnect.BillingPayment.Application.Finance;
using MediatR;

namespace BizConnect.BillingPayment.Application.Features.FinancialLifecycle.Queries.Refunds;

public sealed class RefundsQueryHandler(RefundService service)
    : IRequestHandler<RefundsQuery, IReadOnlyList<RefundView>>
{
    public Task<IReadOnlyList<RefundView>> Handle(RefundsQuery request, CancellationToken cancellationToken) =>
        service.ListAsync(request.InvoiceId, cancellationToken);
}
