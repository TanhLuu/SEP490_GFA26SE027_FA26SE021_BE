using BizConnect.BillingPayment.Application.Abstractions.Messaging;

namespace BizConnect.BillingPayment.Application.Features.FinancialLifecycle.Queries.InvoiceReceipt;
public sealed record InvoiceReceiptQuery(Guid InvoiceId) : IQuery<ReceiptView>;
