using BizConnect.BillingPayment.Application.Configuration;
using MediatR;

namespace BizConnect.BillingPayment.Application.Features.ChargeRules.Commands.Update;

public sealed class UpdateCommandHandler(BillingConfigurationService service)
    : IRequestHandler<UpdateCommand, ChargeRuleView>
{
    public Task<ChargeRuleView> Handle(UpdateCommand request, CancellationToken cancellationToken) =>
        service.UpdateRuleAsync(request.TenantId, request.Id, request.Input, cancellationToken);
}
