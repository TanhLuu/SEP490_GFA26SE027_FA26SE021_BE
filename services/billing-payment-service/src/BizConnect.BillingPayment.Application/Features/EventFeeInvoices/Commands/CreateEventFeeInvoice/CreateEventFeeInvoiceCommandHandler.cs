using BizConnect.BillingPayment.Application.Features.Invoices;
using BizConnect.BillingPayment.Application.Abstractions.Messaging;
using MediatR;
using BizConnect.BillingPayment.Application.Features.EventFeeInvoices;
using BizConnect.BillingPayment.Application.IntegrationEvents;
using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.Domain.Policies;
using static BizConnect.BillingPayment.Application.Common.BillingActor;
using static BizConnect.BillingPayment.Application.Features.EventFeeInvoices.EventFeeInvoiceRules;

namespace BizConnect.BillingPayment.Application.Features.EventFeeInvoices.Commands.CreateEventFeeInvoice;
public sealed class CreateEventFeeInvoiceCommandHandler(IInvoiceStore storeInvoiceStore, IInvoiceSourceStore storeInvoiceSourceStore, IBillingServiceActor caller, TimeProvider clock) : IRequestHandler<CreateEventFeeInvoiceCommand, MembershipFeeInvoiceOutcome>
{
    public Task<MembershipFeeInvoiceOutcome> Handle(CreateEventFeeInvoiceCommand command, CancellationToken ct)
    {
        var request = command.Request;
        caller.EventFeeCaller(request.TenantId, "billing.event-fee.create");
        Require(request.EventId != Guid.Empty && request.RegistrationId != Guid.Empty && request.CompanyId != Guid.Empty && request.DueAt != default, 400, "INVALID_EVENT_FEE_REQUEST");
        var due = InvoiceRules.Utc(request.DueAt);
        return storeInvoiceSourceStore.InSourceTransactionAsync<MembershipFeeInvoiceOutcome>(InvoiceSourceType.EVENT_FEE, request.RegistrationId, request.TenantId, async () =>
        {
            // A retry returns the original snapshot; a registration is never re-priced or invoiced twice.
            var existing = await storeInvoiceSourceStore.BySourceAsync(InvoiceSourceType.EVENT_FEE, request.RegistrationId, null, ct);
            Require(existing.Count <= 1, 409, "INVOICE_SOURCE_INVARIANT_VIOLATION");
            if (existing.Count == 1)
            {
                var invoice = existing[0];
                var lines = await storeInvoiceStore.LinesAsync(invoice.InvoiceId, ct);
                Require(invoice.TenantId == request.TenantId && invoice.PayerType == PayerType.COMPANY && invoice.PayerId == request.CompanyId && invoice.PayeeType == PayeeType.TENANT && invoice.PayeeId == request.TenantId && lines.Count == 1 && lines[0].DescriptionSnapshot == Description(request.EventId) && lines[0].SourceType == "CHARGE_RULE", 409, "SOURCE_IDEMPOTENCY_CONFLICT");
                return new(false, InvoiceUseCaseRules.View(invoice));
            }

            var now = InvoiceRules.Utc(clock.GetUtcNow());
            var rules = await storeInvoiceSourceStore.EffectiveEventRulesAsync(request.TenantId, request.EventId, now, ct);
            Require(rules.Count > 0, 422, "EVENT_FEE_CHARGE_RULE_NOT_AVAILABLE");
            Require(rules.Count == 1, 409, "AMBIGUOUS_EVENT_FEE_CHARGE_RULE");
            Require(ConfigurationRules.PayableAmount(rules[0].Amount), 422, "INVALID_EVENT_FEE_PRICE");
            InvoiceDraft draft;
            InvoiceStatusHistory issued;
            try
            {
                draft = InvoiceRules.CreateDraft(InvoiceSourceType.EVENT_FEE, request.RegistrationId, new(request.TenantId, PayerType.COMPANY, request.CompanyId, PayeeType.TENANT, request.TenantId), [new(Description(request.EventId), 1, rules[0].Amount, "CHARGE_RULE", rules[0].ChargeRuleId)], due, now, ActorType.SYSTEM, null);
                issued = InvoiceRules.Transition(draft.Invoice, InvoiceStatus.ISSUED, 0, now, ActorType.SYSTEM, null, "Event Fee issued");
            }
            catch (InvoicePolicyException e)
            {
                throw new BillingException(e.IsConflict ? 409 : 400, e.Code);
            }

            storeInvoiceSourceStore.AddInvoice(draft.Invoice, draft.Lines, draft.InitialHistory);
            storeInvoiceStore.AddHistory(issued);
            storeInvoiceStore.AddEvent(InvoiceEvents.Changed(draft.Invoice, issued));
            await storeInvoiceStore.SaveAsync(ct);
            return new(true, InvoiceUseCaseRules.View(draft.Invoice));
        }, ct);
    }
}
