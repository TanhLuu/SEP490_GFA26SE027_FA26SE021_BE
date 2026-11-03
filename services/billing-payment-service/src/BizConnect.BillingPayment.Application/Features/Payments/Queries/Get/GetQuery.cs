using BizConnect.BillingPayment.Application.Features.Payments;
using BizConnect.BillingPayment.Application.Abstractions.Messaging;

namespace BizConnect.BillingPayment.Application.Features.Payments.Queries.Get;
public sealed record GetQuery(Guid Id) : IQuery<PaymentStatusView>;
