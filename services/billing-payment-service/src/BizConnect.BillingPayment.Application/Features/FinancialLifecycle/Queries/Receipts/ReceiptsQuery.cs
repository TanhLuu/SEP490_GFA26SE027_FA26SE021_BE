using BizConnect.BillingPayment.Application.Abstractions.Messaging;
using BizConnect.BillingPayment.Application.Finance;
using MediatR;

namespace BizConnect.BillingPayment.Application.Features.FinancialLifecycle.Queries.Receipts;

public sealed record ReceiptsQuery(
    Guid InvoiceId) : IQuery<IReadOnlyList<ReceiptView>>;
