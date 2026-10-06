using BizConnect.BillingPayment.Application.Abstractions.Messaging;
using BizConnect.BillingPayment.Application.Configuration;
using BizConnect.BillingPayment.Application.Finance;
using MediatR;

namespace BizConnect.BillingPayment.Application.Features.FinancialLifecycle.Queries.Transactions;

public sealed record TransactionsQuery(
    Guid InvoiceId,
    int PageNumber,
    int PageSize) : IQuery<Page<TransactionView>>;
