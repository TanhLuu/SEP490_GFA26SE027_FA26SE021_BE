using BizConnect.BillingPayment.Application.Finance;
using MediatR;

namespace BizConnect.BillingPayment.Application.Features.FinancialLifecycle.Commands.Reject;

public sealed class RejectCommandHandler(RefundService service)
    : IRequestHandler<RejectCommand, RefundView>
{
    public Task<RefundView> Handle(RejectCommand request, CancellationToken cancellationToken) =>
        service.DecideAsync(request.Id, request.Approve, cancellationToken);
}
