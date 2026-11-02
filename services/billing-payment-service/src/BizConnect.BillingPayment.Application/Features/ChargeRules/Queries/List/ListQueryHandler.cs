using BizConnect.BillingPayment.Application.Features.ChargeRules;
using BizConnect.BillingPayment.Application.Common;
using MediatR;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.Domain.Policies;
using static BizConnect.BillingPayment.Application.Common.BillingActor;
using static BizConnect.BillingPayment.Application.Common.BillingConfigurationRules;

namespace BizConnect.BillingPayment.Application.Features.ChargeRules.Queries.List;
public sealed class ListQueryHandler(IChargeRuleStore storeChargeRuleStore, IBillingActor actor) : IRequestHandler<ListQuery, Page<ChargeRuleView>>
{
    public async Task<Page<ChargeRuleView>> Handle(ListQuery command, CancellationToken ct)
    {
        var tenantId = command.TenantId;
        var type = command.Type;
        var source = command.Source;
        var status = command.Status;
        var effectiveAt = command.EffectiveAt;
        var page = command.Page;
        var size = command.Size;
        actor.Association(tenantId);
        PageAndStatus(page, size, status);
        Require(type is null || Enum.IsDefined(type.Value), 400, "INVALID_CHARGE_TYPE");
        Require(source is null || source != Guid.Empty, 400, "INVALID_SOURCE_REFERENCE");
        var result = await storeChargeRuleStore.RulesAsync(tenantId, type, source, status, effectiveAt?.ToUniversalTime(), page, size, ct);
        return new(result.Items.Select(View).ToArray(), result.PageNumber, result.PageSize, result.Total);
    }
}
