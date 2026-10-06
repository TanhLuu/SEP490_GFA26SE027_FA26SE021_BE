using BizConnect.BillingPayment.Application.Configuration;
using MediatR;

namespace BizConnect.BillingPayment.Application.Features.TenantPaymentConfigurations.Commands.Update;

public sealed class UpdateCommandHandler(BillingConfigurationService service)
    : IRequestHandler<UpdateCommand, TenantConfigurationView>
{
    public Task<TenantConfigurationView> Handle(UpdateCommand request, CancellationToken cancellationToken) =>
        service.UpdateConfigurationAsync(request.TenantId, request.Id, request.Input, cancellationToken);
}
