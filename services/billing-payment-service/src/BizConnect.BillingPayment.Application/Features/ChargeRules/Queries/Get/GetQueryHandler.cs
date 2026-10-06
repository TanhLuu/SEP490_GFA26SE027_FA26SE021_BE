using BizConnect.BillingPayment.Application.Configuration;
using MediatR;

namespace BizConnect.BillingPayment.Application.Features.ChargeRules.Queries.Get;

public sealed class GetQueryHandler(BillingConfigurationService service)
    : IRequestHandler<GetQuery, ChargeRuleView>
{
    public Task<ChargeRuleView> Handle(GetQuery request, CancellationToken cancellationToken) =>
        service.GetRuleAsync(request.TenantId, request.Id, cancellationToken);
}
