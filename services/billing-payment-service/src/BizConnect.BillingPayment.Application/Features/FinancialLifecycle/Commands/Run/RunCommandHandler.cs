using BizConnect.BillingPayment.Application.Finance;
using MediatR;

namespace BizConnect.BillingPayment.Application.Features.FinancialLifecycle.Commands.Run;

public sealed class RunCommandHandler(ReconciliationService service)
    : IRequestHandler<RunCommand, ReconciliationView>
{
    public Task<ReconciliationView> Handle(RunCommand request, CancellationToken cancellationToken) =>
        service.RunAsync(request.Id, cancellationToken);
}
