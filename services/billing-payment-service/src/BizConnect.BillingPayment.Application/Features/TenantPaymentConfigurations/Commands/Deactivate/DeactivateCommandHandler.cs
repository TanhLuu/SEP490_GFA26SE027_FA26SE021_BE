using BizConnect.BillingPayment.Application.Configuration;
using MediatR;

namespace BizConnect.BillingPayment.Application.Features.TenantPaymentConfigurations.Commands.Deactivate;

public sealed class DeactivateCommandHandler(BillingConfigurationService service)
    : IRequestHandler<DeactivateCommand, TenantConfigurationView>
{
    public Task<TenantConfigurationView> Handle(DeactivateCommand request, CancellationToken cancellationToken) =>
        service.ConfigurationStatusAsync(request.TenantId, request.Id, request.Active, cancellationToken);
}
