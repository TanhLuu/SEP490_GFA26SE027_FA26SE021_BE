using BizConnect.BillingPayment.Application.Finance;
using MediatR;

namespace BizConnect.BillingPayment.Application.Features.FinancialLifecycle.Commands.Refresh;

public sealed class RefreshCommandHandler(RefundService service)
    : IRequestHandler<RefreshCommand, RefundView>
{
    public Task<RefundView> Handle(RefreshCommand request, CancellationToken cancellationToken) =>
        service.ExecuteAsync(request.Id, request.Recovery, cancellationToken);
}
