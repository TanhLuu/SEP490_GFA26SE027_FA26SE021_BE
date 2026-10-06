using BizConnect.BillingPayment.Application.Configuration;
using MediatR;

namespace BizConnect.BillingPayment.Application.Features.PaymentChannels.Queries.Get;

public sealed class GetQueryHandler(BillingConfigurationService service)
    : IRequestHandler<GetQuery, PaymentChannelView>
{
    public Task<PaymentChannelView> Handle(GetQuery request, CancellationToken cancellationToken) =>
        service.ChannelAsync(cancellationToken);
}
