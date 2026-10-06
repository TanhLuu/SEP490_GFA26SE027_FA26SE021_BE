using BizConnect.BillingPayment.Application.Finance;
using MediatR;

namespace BizConnect.BillingPayment.Application.Features.FinancialLifecycle.Queries.Refund;

public sealed class RefundQueryHandler(RefundService service)
    : IRequestHandler<RefundQuery, RefundView>
{
    public Task<RefundView> Handle(RefundQuery request, CancellationToken cancellationToken) =>
        service.GetAsync(request.Id, cancellationToken);
}
