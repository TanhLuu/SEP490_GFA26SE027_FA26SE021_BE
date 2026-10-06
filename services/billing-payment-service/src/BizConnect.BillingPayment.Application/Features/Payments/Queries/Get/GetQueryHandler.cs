using BizConnect.BillingPayment.Application.Payments;
using MediatR;

namespace BizConnect.BillingPayment.Application.Features.Payments.Queries.Get;

public sealed class GetQueryHandler(PaymentService service)
    : IRequestHandler<GetQuery, PaymentStatusView>
{
    public Task<PaymentStatusView> Handle(GetQuery request, CancellationToken cancellationToken) =>
        service.GetAsync(request.Id, cancellationToken);
}
