using BizConnect.BillingPayment.Application.Abstractions.Messaging;
using BizConnect.BillingPayment.Application.Finance;

namespace BizConnect.BillingPayment.Application.Features.FinancialLifecycle.Queries.Receipt;

public sealed record ReceiptQuery(
    Guid Id) : IQuery<ReceiptView>;
