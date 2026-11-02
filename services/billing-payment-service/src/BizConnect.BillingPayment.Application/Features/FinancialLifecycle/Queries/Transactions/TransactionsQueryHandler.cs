using BizConnect.BillingPayment.Application.Features.FinancialLifecycle;
using BizConnect.BillingPayment.Application.Common;
using MediatR;
using BizConnect.BillingPayment.Application.Features.Payments;

namespace BizConnect.BillingPayment.Application.Features.FinancialLifecycle.Queries.Transactions;
public sealed class TransactionsQueryHandler(IFinancialStore storeFinancialStore, IFinancialHistoryStore storeFinancialHistoryStore, IBillingActor actor) : IRequestHandler<TransactionsQuery, Page<TransactionView>>
{
    public async Task<Page<TransactionView>> Handle(TransactionsQuery command, CancellationToken ct)
    {
        var invoiceId = command.InvoiceId;
        var pageNumber = command.PageNumber;
        var pageSize = command.PageSize;
        BillingActor.Require(pageNumber > 0 && pageNumber <= 1000000 && pageSize is >= 1 and <= 100, 400, "INVALID_PAGE");
        var invoice = await storeFinancialStore.InvoiceAsync(invoiceId, ct) ?? throw new BillingException(404, "INVOICE_NOT_FOUND");
        PaymentRules.Access(actor.Identity, invoice, false);
        var page = await storeFinancialHistoryStore.TransactionsAsync(invoiceId, pageNumber, pageSize, ct);
        return new(page.Items.Select(x => new TransactionView(x.PaymentTransactionId, x.TransactionType, x.Amount, x.Status, x.OccurredAt, x.VerifiedAt)).ToArray(), page.PageNumber, page.PageSize, page.Total);
    }
}
