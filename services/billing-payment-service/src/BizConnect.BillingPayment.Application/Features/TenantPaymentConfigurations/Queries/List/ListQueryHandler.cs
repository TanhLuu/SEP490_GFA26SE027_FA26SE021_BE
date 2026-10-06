using BizConnect.BillingPayment.Application.Configuration;
using MediatR;

namespace BizConnect.BillingPayment.Application.Features.TenantPaymentConfigurations.Queries.List;

public sealed class ListQueryHandler(BillingConfigurationService service)
    : IRequestHandler<ListQuery, Page<TenantConfigurationView>>
{
    public Task<Page<TenantConfigurationView>> Handle(ListQuery request, CancellationToken cancellationToken) =>
        service.ConfigurationsAsync(request.TenantId, request.Status, request.Page, request.Size, cancellationToken);
}
