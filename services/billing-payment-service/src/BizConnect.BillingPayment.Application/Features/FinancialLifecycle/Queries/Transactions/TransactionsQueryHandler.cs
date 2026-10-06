using BizConnect.BillingPayment.Application.Configuration;
using BizConnect.BillingPayment.Application.Finance;
using MediatR;

namespace BizConnect.BillingPayment.Application.Features.FinancialLifecycle.Queries.Transactions;

public sealed class TransactionsQueryHandler(FinancialHistoryService service)
    : IRequestHandler<TransactionsQuery, Page<TransactionView>>
{
    public Task<Page<TransactionView>> Handle(TransactionsQuery request, CancellationToken cancellationToken) =>
        service.GetAsync(request.InvoiceId, request.PageNumber, request.PageSize, cancellationToken);
}
