using BizConnect.BillingPayment.Application.Features.ChargeRules;
using MediatR;
using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.Domain.Policies;
using static BizConnect.BillingPayment.Application.Common.BillingActor;
using static BizConnect.BillingPayment.Application.Common.BillingConfigurationRules;

namespace BizConnect.BillingPayment.Application.Features.ChargeRules.Queries.Get;
public sealed class GetQueryHandler(MediatR.IMediator mediator, IBillingActor actor) : IRequestHandler<GetQuery, ChargeRuleView>
{
    public async Task<ChargeRuleView> Handle(GetQuery command, CancellationToken ct)
    {
        var tenantId = command.TenantId;
        var id = command.Id;
        actor.Association(tenantId);
        return View(await mediator.Send(new BizConnect.BillingPayment.Application.Features.ChargeRules.Queries.BillingConfigurationRule.BillingConfigurationRuleQuery(tenantId, id), ct));
    }
}
