using BizConnect.BillingPayment.Application.Features.Payments;
using BizConnect.BillingPayment.Application.IntegrationEvents;
using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.Domain.Policies;
using MediatR;

namespace BizConnect.BillingPayment.Application.Features.Payments.Commands.PaymentCancelEventFees;
public sealed class PaymentCancelEventFeesCommandHandler(PaymentCancellationActions cancellation, PaymentSettlementActions settlement, IPaymentStore storePaymentStore, IPaymentSettlementStore storePaymentSettlementStore, IEventFeeCancellationStore storeEventFeeCancellationStore, TimeProvider clock) : IRequestHandler<PaymentCancelEventFeesCommand, MediatR.Unit>
{
    private DateTimeOffset Now => InvoiceRules.Utc(clock.GetUtcNow());

    public async Task<MediatR.Unit> Handle(PaymentCancelEventFeesCommand command, CancellationToken ct)
    {
        var tenant = command.tenant;
        var operation = command.operation;
        var registrations = command.registrations;
        var caller = command.caller;
        caller.EventFeeCaller(tenant, "billing.event-fee.create");
        BillingActor.Require(operation != Guid.Empty && registrations.Count is> 0 and <= 10000 && !registrations.Contains(Guid.Empty), 400, "INVALID_EVENT_CANCELLATION");
        var known = await storeEventFeeCancellationStore.EventFeeInvoicesAsync(tenant, registrations, ct);
        void Source(Invoice invoice) => BillingActor.Require(invoice.PayerType == PayerType.COMPANY && invoice.PayeeType == PayeeType.TENANT && invoice.PayeeId == tenant,
            409, "EVENT_INVOICE_SOURCE_MISMATCH");
        var closures = new Dictionary<Guid, VerifiedCheckoutClosure>();
        foreach (var invoice in known.OrderBy(i => i.InvoiceId))
        {
            Source(invoice);
            closures[invoice.InvoiceId] = await cancellation.PrepareUnpaidAsync(invoice, ct, "EVENT", verifyClosed: true);
        }
        await storePaymentStore.InRequestAsync(operation, async () =>
        {
            var latest = await storeEventFeeCancellationStore.EventFeeInvoicesAsync(tenant, registrations, ct);
            BillingActor.Require(latest.Select(i => i.InvoiceId).ToHashSet().SetEquals(closures.Keys), 409, "EVENT_PAYMENT_CANCELLATION_PENDING");
            foreach (var id in known.Select(i => i.InvoiceId).Order())
                await storePaymentStore.LockInvoiceAsync(id, ct);
            // Source creation is serialized by Community's event lock; reload invoice state after financial locks.
            foreach (var row in known.OrderBy(i => i.InvoiceId))
            {
                var invoice = await settlement.InvoiceAsync(row.InvoiceId, ct);
                Source(invoice);
                await cancellation.ApplyClosureAsync(invoice, closures[invoice.InvoiceId], ct, "EVENT");

                if (invoice.Status == InvoiceStatus.VOID)
                    continue;
                var history = InvoiceRules.Transition(invoice, InvoiceStatus.VOID, invoice.Version, Now, ActorType.SYSTEM, null, "Unpaid event registration cancelled");
                storePaymentSettlementStore.AddTransition(history, InvoiceEvents.Changed(invoice, history));
            }

            await storePaymentStore.SaveAsync(ct);
            return true;
        }, ct);
        return MediatR.Unit.Value;
    }
}
