using BizConnect.BillingPayment.Application.Configuration;
using MediatR;

namespace BizConnect.BillingPayment.Application.Features.ChargeRules.Queries.List;

public sealed class ListQueryHandler(BillingConfigurationService service)
    : IRequestHandler<ListQuery, Page<ChargeRuleView>>
{
    public Task<Page<ChargeRuleView>> Handle(ListQuery request, CancellationToken cancellationToken) =>
        service.RulesAsync(request.TenantId, request.Type, request.Source, request.Status, request.EffectiveAt, request.Page, request.Size, cancellationToken);
}
