using BizConnect.BillingPayment.Application.Finance;
using MediatR;

namespace BizConnect.BillingPayment.Application.Features.FinancialLifecycle.Commands.Close;

public sealed class CloseCommandHandler(ReconciliationService service)
    : IRequestHandler<CloseCommand, ReconciliationView>
{
    public Task<ReconciliationView> Handle(CloseCommand request, CancellationToken cancellationToken) =>
        service.CloseAsync(request.Id, cancellationToken);
}
