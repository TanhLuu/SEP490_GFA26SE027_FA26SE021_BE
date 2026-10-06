using BizConnect.BillingPayment.Application.Finance;
using MediatR;

namespace BizConnect.BillingPayment.Application.Features.FinancialLifecycle.Queries.GetBatch;

public sealed class GetBatchQueryHandler(ReconciliationService service)
    : IRequestHandler<GetBatchQuery, ReconciliationView>
{
    public Task<ReconciliationView> Handle(GetBatchQuery request, CancellationToken cancellationToken) =>
        service.GetAsync(request.Id, cancellationToken);
}
