using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.Domain.Policies;
using MediatR;

namespace BizConnect.BillingPayment.Application.Features.PaymentChannels;
// Public checkout metadata only. No merchant IDs, credential references or keys.
public sealed record PlatformPaymentChannelView(bool Available, string? ProviderCode, string? DisplayName);
