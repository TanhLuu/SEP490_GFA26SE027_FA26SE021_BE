using BizConnect.BillingPayment.Application.Abstractions.Messaging;
using BizConnect.BillingPayment.Application.Configuration;
using MediatR;

namespace BizConnect.BillingPayment.Application.Features.PaymentChannels.Queries.Get;

public sealed record GetQuery() : IQuery<PaymentChannelView>;
