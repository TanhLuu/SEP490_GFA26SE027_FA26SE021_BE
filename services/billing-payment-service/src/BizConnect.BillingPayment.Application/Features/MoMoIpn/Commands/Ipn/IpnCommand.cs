using BizConnect.BillingPayment.Application.Abstractions.Messaging;
using BizConnect.BillingPayment.Application.Payments;
using MediatR;

namespace BizConnect.BillingPayment.Application.Features.MoMoIpn.Commands.Ipn;

public sealed record IpnCommand(
    global::BizConnect.BillingPayment.Application.Payments.MoMoIpn Request) : ICommand<Unit>;
