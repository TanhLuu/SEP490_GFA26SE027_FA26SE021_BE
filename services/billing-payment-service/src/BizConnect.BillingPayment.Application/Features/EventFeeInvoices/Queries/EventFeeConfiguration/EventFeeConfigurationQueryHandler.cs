using BizConnect.BillingPayment.Application.IntegrationEvents;
using BizConnect.BillingPayment.Application.Features.Invoices;
using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.Domain.Policies;
using static BizConnect.BillingPayment.Application.Common.BillingActor;
using MediatR;

namespace BizConnect.BillingPayment.Application.Features.EventFeeInvoices.Queries.EventFeeConfiguration;
public sealed class EventFeeConfigurationQueryHandler(IInvoiceSourceStore storeInvoiceSourceStore, IBillingServiceActor caller, TimeProvider clock) : IRequestHandler<EventFeeConfigurationQuery, EventFeeConfigurationV1>
{
    public async Task<EventFeeConfigurationV1> Handle(EventFeeConfigurationQuery request, CancellationToken ct)
    {
        var tenant = request.Tenant;
        var eventId = request.EventId;
        caller.EventFeeCaller(tenant, "billing.event-fee.read");
        Require(eventId != Guid.Empty, 400, "INVALID_EVENT_ID");
        var rules = await storeInvoiceSourceStore.EffectiveEventRulesAsync(tenant, eventId, InvoiceRules.Utc(clock.GetUtcNow()), ct);
        var valid = rules.Count == 1 && ConfigurationRules.PayableAmount(rules[0].Amount);
        return new(tenant, eventId, valid, valid ? rules[0].Amount : null);
    }
}
