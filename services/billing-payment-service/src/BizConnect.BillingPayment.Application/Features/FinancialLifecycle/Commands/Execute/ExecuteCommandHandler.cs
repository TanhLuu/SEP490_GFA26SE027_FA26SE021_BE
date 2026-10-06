using BizConnect.BillingPayment.Application.Finance;
using MediatR;

namespace BizConnect.BillingPayment.Application.Features.FinancialLifecycle.Commands.Execute;

public sealed class ExecuteCommandHandler(RefundService service)
    : IRequestHandler<ExecuteCommand, RefundView>
{
    public Task<RefundView> Handle(ExecuteCommand request, CancellationToken cancellationToken) =>
        service.ExecuteAsync(request.Id, request.Recovery, cancellationToken);
}
