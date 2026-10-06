using BizConnect.BillingPayment.Application.Finance;
using MediatR;

namespace BizConnect.BillingPayment.Application.Features.FinancialLifecycle.Commands.Start;

public sealed class StartCommandHandler(ReconciliationService service)
    : IRequestHandler<StartCommand, ReconciliationView>
{
    public Task<ReconciliationView> Handle(StartCommand request, CancellationToken cancellationToken) =>
        service.StartAsync(request.Request, cancellationToken);
}
