using BizConnect.BillingPayment.Application.Features.MerchantConfiguration;
using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.Domain.Policies;
using MediatR;

namespace BizConnect.BillingPayment.Application.Features.PaymentChannels.Queries.ListPaymentChannels;
public sealed record ListPaymentChannelsQuery : IRequest<IReadOnlyList<PaymentChannelView>>;
