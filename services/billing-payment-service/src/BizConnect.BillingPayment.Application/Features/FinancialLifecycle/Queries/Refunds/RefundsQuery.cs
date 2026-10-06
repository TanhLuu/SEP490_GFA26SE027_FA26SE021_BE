using BizConnect.BillingPayment.Application.Abstractions.Messaging;
using BizConnect.BillingPayment.Application.Finance;
using MediatR;

namespace BizConnect.BillingPayment.Application.Features.FinancialLifecycle.Queries.Refunds;

public sealed record RefundsQuery(
    Guid InvoiceId) : IQuery<IReadOnlyList<RefundView>>;
