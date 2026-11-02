using BizConnect.BillingPayment.Application.Features.FinancialLifecycle;
using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Application.Abstractions.Messaging;

namespace BizConnect.BillingPayment.Application.Features.FinancialLifecycle.Queries.Transactions;
public sealed record TransactionsQuery(Guid InvoiceId, int PageNumber, int PageSize) : IQuery<Page<TransactionView>>;
