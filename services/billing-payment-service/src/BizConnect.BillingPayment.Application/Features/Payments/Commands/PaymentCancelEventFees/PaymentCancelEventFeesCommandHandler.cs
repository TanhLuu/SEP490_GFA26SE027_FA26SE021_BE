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
        // The fee is paid straight into the association's account and BizConnect does not refund: when the
        // whole event is cancelled, collected fees are left as they are and only the unpaid ones are voided.
        var keepCollected = command.keepCollected;
        var closures = new Dictionary<Guid, VerifiedCheckoutClosure>();
        foreach (var invoice in known.OrderBy(i => i.InvoiceId))
        {
            Source(invoice);
            if (keepCollected && Collected(invoice))
                continue;
            try
            {
                closures[invoice.InvoiceId] = await cancellation.PrepareUnpaidAsync(invoice, ct, "EVENT", verifyClosed: true);
            }
            catch (BillingException error) when (keepCollected && error.Code == "EVENT_PAYMENT_ALREADY_COLLECTED")
            {
                // PayOS reports the checkout paid before the webhook settled the invoice: kept as collected.
            }
        }
        await storePaymentStore.InRequestAsync(operation, async () =>
        {
            var latest = await storeEventFeeCancellationStore.EventFeeInvoicesAsync(tenant, registrations, ct);
            BillingActor.Require(latest.Select(i => i.InvoiceId).ToHashSet().SetEquals(known.Select(i => i.InvoiceId)), 409, "EVENT_PAYMENT_CANCELLATION_PENDING");
            foreach (var id in known.Select(i => i.InvoiceId).Order())
                await storePaymentStore.LockInvoiceAsync(id, ct);
            // Source creation is serialized by Community's event lock; reload invoice state after financial locks.
            foreach (var id in closures.Keys.Order())
            {
                var invoice = await settlement.InvoiceAsync(id, ct);
                Source(invoice);
                if (keepCollected && Collected(invoice))
                    continue;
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

    private static bool Collected(Invoice invoice) => invoice.Status == InvoiceStatus.PAID || invoice.PaidAmount > 0;
}
