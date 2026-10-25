using BizConnect.BillingPayment.Application.Abstractions.Messaging;
using BizConnect.BillingPayment.Application.Payments;

namespace BizConnect.BillingPayment.Application.Features.Payments.Queries.Get;

public sealed record GetQuery(
    Guid Id) : IQuery<PaymentStatusView>;
