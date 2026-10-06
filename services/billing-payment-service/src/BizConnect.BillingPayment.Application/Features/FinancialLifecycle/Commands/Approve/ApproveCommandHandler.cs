using BizConnect.BillingPayment.Application.Finance;
using MediatR;

namespace BizConnect.BillingPayment.Application.Features.FinancialLifecycle.Commands.Approve;

public sealed class ApproveCommandHandler(RefundService service)
    : IRequestHandler<ApproveCommand, RefundView>
{
    public Task<RefundView> Handle(ApproveCommand request, CancellationToken cancellationToken) =>
        service.DecideAsync(request.Id, request.Approve, cancellationToken);
}
