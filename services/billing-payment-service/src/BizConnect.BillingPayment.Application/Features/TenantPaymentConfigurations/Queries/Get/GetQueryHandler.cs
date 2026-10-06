using BizConnect.BillingPayment.Application.Configuration;
using MediatR;

namespace BizConnect.BillingPayment.Application.Features.TenantPaymentConfigurations.Queries.Get;

public sealed class GetQueryHandler(BillingConfigurationService service)
    : IRequestHandler<GetQuery, TenantConfigurationView>
{
    public Task<TenantConfigurationView> Handle(GetQuery request, CancellationToken cancellationToken) =>
        service.GetConfigurationAsync(request.TenantId, request.Id, cancellationToken);
}
