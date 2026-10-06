using BizConnect.BillingPayment.Application.Configuration;
using MediatR;

namespace BizConnect.BillingPayment.Application.Features.ChargeRules.Commands.Activate;

public sealed class ActivateCommandHandler(BillingConfigurationService service)
    : IRequestHandler<ActivateCommand, ChargeRuleView>
{
    public Task<ChargeRuleView> Handle(ActivateCommand request, CancellationToken cancellationToken) =>
        service.RuleStatusAsync(request.TenantId, request.Id, request.Active, cancellationToken);
}
