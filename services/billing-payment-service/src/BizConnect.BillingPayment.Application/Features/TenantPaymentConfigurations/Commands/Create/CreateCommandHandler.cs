using BizConnect.BillingPayment.Application.Configuration;
using MediatR;

namespace BizConnect.BillingPayment.Application.Features.TenantPaymentConfigurations.Commands.Create;

public sealed class CreateCommandHandler(BillingConfigurationService service)
    : IRequestHandler<CreateCommand, TenantConfigurationView>
{
    public Task<TenantConfigurationView> Handle(CreateCommand request, CancellationToken cancellationToken) =>
        service.CreateConfigurationAsync(request.Input, cancellationToken);
}
