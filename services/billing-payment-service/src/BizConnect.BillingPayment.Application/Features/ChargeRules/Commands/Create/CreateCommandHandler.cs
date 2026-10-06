using BizConnect.BillingPayment.Application.Configuration;
using MediatR;

namespace BizConnect.BillingPayment.Application.Features.ChargeRules.Commands.Create;

public sealed class CreateCommandHandler(BillingConfigurationService service)
    : IRequestHandler<CreateCommand, ChargeRuleView>
{
    public Task<ChargeRuleView> Handle(CreateCommand request, CancellationToken cancellationToken) =>
        service.CreateRuleAsync(request.Input, cancellationToken);
}
