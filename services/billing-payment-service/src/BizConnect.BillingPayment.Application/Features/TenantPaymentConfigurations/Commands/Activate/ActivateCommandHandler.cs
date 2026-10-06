using BizConnect.BillingPayment.Application.Configuration;
using MediatR;

namespace BizConnect.BillingPayment.Application.Features.TenantPaymentConfigurations.Commands.Activate;

public sealed class ActivateCommandHandler(BillingConfigurationService service)
    : IRequestHandler<ActivateCommand, TenantConfigurationView>
{
    public Task<TenantConfigurationView> Handle(ActivateCommand request, CancellationToken cancellationToken) =>
        service.ConfigurationStatusAsync(request.TenantId, request.Id, request.Active, cancellationToken);
}
