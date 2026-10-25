using BizConnect.BillingPayment.Application.Abstractions.Messaging;
using BizConnect.BillingPayment.Application.Finance;

namespace BizConnect.BillingPayment.Application.Features.FinancialLifecycle.Queries.Receipts;

public sealed record ReceiptsQuery(
    Guid InvoiceId) : IQuery<IReadOnlyList<ReceiptView>>;
