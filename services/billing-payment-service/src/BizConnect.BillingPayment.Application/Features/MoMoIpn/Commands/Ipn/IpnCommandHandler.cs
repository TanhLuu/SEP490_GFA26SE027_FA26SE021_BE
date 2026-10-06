using BizConnect.BillingPayment.Application.Payments;
using MediatR;

namespace BizConnect.BillingPayment.Application.Features.MoMoIpn.Commands.Ipn;

public sealed class IpnCommandHandler(PaymentService service)
    : IRequestHandler<IpnCommand, Unit>
{
    public async Task<Unit> Handle(IpnCommand request, CancellationToken cancellationToken)
    {
        await service.IpnAsync(request.Request, cancellationToken);
        return Unit.Value;
    }
}
