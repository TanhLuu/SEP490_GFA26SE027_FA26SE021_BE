using BizConnect.BillingPayment.Application.Features.FinancialLifecycle;
using BizConnect.BillingPayment.Application.Abstractions.Messaging;

namespace BizConnect.BillingPayment.Application.Features.FinancialLifecycle.Queries.Receipts;
public sealed record ReceiptsQuery(Guid InvoiceId) : IQuery<IReadOnlyList<ReceiptView>>;
