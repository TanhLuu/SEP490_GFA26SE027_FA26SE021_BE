using BizConnect.BillingPayment.Application.Configuration;
using MediatR;

namespace BizConnect.BillingPayment.Application.Features.ChargeRules.Commands.Deactivate;

public sealed class DeactivateCommandHandler(BillingConfigurationService service)
    : IRequestHandler<DeactivateCommand, ChargeRuleView>
{
    public Task<ChargeRuleView> Handle(DeactivateCommand request, CancellationToken cancellationToken) =>
        service.RuleStatusAsync(request.TenantId, request.Id, request.Active, cancellationToken);
}
