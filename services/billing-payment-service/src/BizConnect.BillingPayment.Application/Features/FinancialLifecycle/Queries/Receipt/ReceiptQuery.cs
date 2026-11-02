using BizConnect.BillingPayment.Application.Features.FinancialLifecycle;
using BizConnect.BillingPayment.Application.Abstractions.Messaging;

namespace BizConnect.BillingPayment.Application.Features.FinancialLifecycle.Queries.Receipt;
public sealed record ReceiptQuery(Guid Id) : IQuery<ReceiptView>;
