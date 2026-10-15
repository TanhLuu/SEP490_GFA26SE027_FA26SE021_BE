using BizConnect.BillingPayment.Application.Configuration;
using MediatR;

namespace BizConnect.BillingPayment.Application.Features.PaymentChannels.Queries.Available;

public sealed record AvailableQuery(Guid TenantId) : IRequest<IReadOnlyList<PaymentChannelView>>;

public sealed class AvailableQueryHandler(BillingConfigurationService service)
    : IRequestHandler<AvailableQuery, IReadOnlyList<PaymentChannelView>>
{
    public Task<IReadOnlyList<PaymentChannelView>> Handle(AvailableQuery request, CancellationToken ct) =>
        service.AvailableChannelsAsync(request.TenantId, ct);
}
