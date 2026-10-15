using BizConnect.BillingPayment.Application.Configuration;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.Domain.Policies;
using static BizConnect.BillingPayment.Application.Configuration.BillingActor;

namespace BizConnect.BillingPayment.Application.Invoices;

/// <summary>Community asks for the fee invoice of one paid-event registration (the registration is the source).</summary>
public sealed record EventFeeInvoiceRequestV1(Guid TenantId, Guid EventId, Guid RegistrationId, Guid CompanyId, DateTimeOffset DueAt);
/// <summary>Whether the event has exactly one effective, valid EVENT_FEE charge rule (set by the association).</summary>
public sealed record EventFeeConfigurationV1(Guid TenantId, Guid EventId, bool Configured, decimal? Amount);

/// <summary>
/// Event fees: the price is the association's ACTIVE `EVENT_FEE` charge rule whose source is the event. Only the
/// Community service (service token bound to the tenant) creates or reads these invoices.
/// </summary>
public sealed class EventFeeInvoiceService(IInvoiceStore store, BillingServiceActor caller, TimeProvider clock)
{
    private static string Description(Guid eventId) => $"Event Fee for event {eventId:D}";

    public async Task<EventFeeConfigurationV1> ConfigurationAsync(Guid tenant, Guid eventId, CancellationToken ct)
    {
        caller.EventFeeCaller(tenant, "billing.event-fee.read");
        Require(eventId != Guid.Empty, 400, "INVALID_EVENT_ID");
        var rules = await store.EffectiveEventRulesAsync(tenant, eventId, InvoiceRules.Utc(clock.GetUtcNow()), ct);
        var valid = rules.Count == 1 && ConfigurationRules.Amount(rules[0].Amount) && rules[0].Amount >= 1000;
        return new(tenant, eventId, valid, valid ? rules[0].Amount : null);
    }

    public Task<MembershipFeeInvoiceOutcome> CreateAsync(EventFeeInvoiceRequestV1 request, CancellationToken ct)
    {
        caller.EventFeeCaller(request.TenantId, "billing.event-fee.create");
        Require(request.EventId != Guid.Empty && request.RegistrationId != Guid.Empty && request.CompanyId != Guid.Empty &&
            request.DueAt != default, 400, "INVALID_EVENT_FEE_REQUEST");
        var due = InvoiceRules.Utc(request.DueAt);
        return store.InSourceTransactionAsync<MembershipFeeInvoiceOutcome>(InvoiceSourceType.EVENT_FEE, request.RegistrationId, request.TenantId, async () =>
        {
            // A retry returns the original snapshot; a registration is never re-priced or invoiced twice.
            var existing = await store.BySourceAsync(InvoiceSourceType.EVENT_FEE, request.RegistrationId, null, ct);
            Require(existing.Count <= 1, 409, "INVOICE_SOURCE_INVARIANT_VIOLATION");
            if (existing.Count == 1)
            {
                var invoice = existing[0]; var lines = await store.LinesAsync(invoice.InvoiceId, ct);
                Require(invoice.TenantId == request.TenantId && invoice.PayerType == PayerType.COMPANY && invoice.PayerId == request.CompanyId &&
                    invoice.PayeeType == PayeeType.TENANT && invoice.PayeeId == request.TenantId &&
                    lines.Count == 1 && lines[0].DescriptionSnapshot == Description(request.EventId) && lines[0].SourceType == "CHARGE_RULE",
                    409, "SOURCE_IDEMPOTENCY_CONFLICT");
                return new(false, InvoiceService.View(invoice));
            }
            var now = InvoiceRules.Utc(clock.GetUtcNow());
            var rules = await store.EffectiveEventRulesAsync(request.TenantId, request.EventId, now, ct);
            Require(rules.Count > 0, 422, "EVENT_FEE_CHARGE_RULE_NOT_AVAILABLE");
            Require(rules.Count == 1, 409, "AMBIGUOUS_EVENT_FEE_CHARGE_RULE");
            Require(ConfigurationRules.Amount(rules[0].Amount) && rules[0].Amount >= 1000, 422, "INVALID_EVENT_FEE_PRICE");
            InvoiceDraft draft; InvoiceStatusHistory issued;
            try
            {
                draft = InvoiceRules.CreateDraft(InvoiceSourceType.EVENT_FEE, request.RegistrationId,
                    new(request.TenantId, PayerType.COMPANY, request.CompanyId, PayeeType.TENANT, request.TenantId),
                    [new(Description(request.EventId), 1, rules[0].Amount, "CHARGE_RULE", rules[0].ChargeRuleId)],
                    due, now, ActorType.SYSTEM, null);
                issued = InvoiceRules.Transition(draft.Invoice, InvoiceStatus.ISSUED, 0, now, ActorType.SYSTEM, null, "Event Fee issued");
            }
            catch (InvoicePolicyException e) { throw new BillingException(e.IsConflict ? 409 : 400, e.Code); }
            store.AddInvoice(draft.Invoice, draft.Lines, draft.InitialHistory); store.AddHistory(issued);
            store.AddEvent(InvoiceEvents.Changed(draft.Invoice, issued));
            await store.SaveAsync(ct);
            return new(true, InvoiceService.View(draft.Invoice));
        }, ct);
    }

    /// <summary>The invoice of one registration, so Community can confirm the registration once it is PAID.</summary>
    public async Task<InvoiceResultV1> BySourceAsync(Guid registration, Guid tenant, CancellationToken ct)
    {
        caller.EventFeeCaller(tenant, "billing.event-fee.read");
        Require(registration != Guid.Empty, 400, "INVALID_SOURCE_ID");
        var rows = await store.BySourceAsync(InvoiceSourceType.EVENT_FEE, registration, tenant, ct);
        Require(rows.Count <= 1, 409, "INVOICE_SOURCE_INVARIANT_VIOLATION");
        return InvoiceService.View(rows.SingleOrDefault() ?? throw new BillingException(404, "INVOICE_NOT_FOUND"));
    }
}
