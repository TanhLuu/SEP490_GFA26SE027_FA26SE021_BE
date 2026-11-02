using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.Domain.Policies;
using MediatR;

namespace BizConnect.BillingPayment.Application.Features.PaymentChannels.Queries.GetPlatformPaymentChannel;
public sealed record GetPlatformPaymentChannelQuery : IRequest<PlatformPaymentChannelView>;
