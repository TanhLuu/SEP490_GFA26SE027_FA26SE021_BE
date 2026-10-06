using BizConnect.BillingPayment.Application.Configuration;
using MediatR;

namespace BizConnect.BillingPayment.Application.Features.TenantPaymentConfigurations.Commands.Default;

public sealed class DefaultCommandHandler(BillingConfigurationService service)
    : IRequestHandler<DefaultCommand, TenantConfigurationView>
{
    public Task<TenantConfigurationView> Handle(DefaultCommand request, CancellationToken cancellationToken) =>
        service.DefaultAsync(request.TenantId, request.Id, cancellationToken);
}
