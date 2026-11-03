using BizConnect.BillingPayment.Application.Features.ChargeRules;
using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.Domain.Policies;
using static BizConnect.BillingPayment.Application.Common.BillingActor;
using MediatR;
using static BizConnect.BillingPayment.Application.Common.BillingConfigurationRules;

namespace BizConnect.BillingPayment.Application.Features.ChargeRules.Queries.BillingConfigurationRule;
public sealed class BillingConfigurationRuleQueryHandler(IChargeRuleStore storeChargeRuleStore) : IRequestHandler<BillingConfigurationRuleQuery, ChargeRule>
{
    public async Task<ChargeRule> Handle(BillingConfigurationRuleQuery command, CancellationToken ct)
    {
        var tenant = command.tenant;
        var id = command.id;
        return await storeChargeRuleStore.RuleAsync(id, tenant, ct) ?? throw new BillingException(404, "CHARGE_RULE_NOT_FOUND");
    }
}
