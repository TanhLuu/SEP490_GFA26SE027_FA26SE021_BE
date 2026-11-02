using BizConnect.BillingPayment.Application.Features.PaymentChannels;
using BizConnect.BillingPayment.Application.Abstractions.Messaging;

namespace BizConnect.BillingPayment.Application.Features.PaymentChannels.Queries.Get;
public sealed record GetQuery() : IQuery<PaymentChannelView>;
