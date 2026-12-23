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
        foreach (var invoice in known)
            Source(invoice);
        // An invoice issued meanwhile was not examined: the caller retries with it.
        async Task UnchangedAsync() => BillingActor.Require((await storeEventFeeCancellationStore.EventFeeInvoicesAsync(tenant, registrations, ct)).Select(i => i.InvoiceId).ToHashSet().SetEquals(known.Select(i => i.InvoiceId)), 409, "EVENT_PAYMENT_CANCELLATION_PENDING");
        if (!keepCollected)
        {
            await CancelAsync(operation, known, false, UnchangedAsync, ct);
            return MediatR.Unit.Value;
        }

        BillingException? refused = null;
        // The whole event, one invoice at a time: a checkout PayOS cannot answer for never keeps the others payable.
        foreach (var invoice in known.Where(i => !Collected(i) && i.Status != InvoiceStatus.VOID).OrderBy(i => i.InvoiceId))
        {
            try
            {
                await CancelAsync(invoice.InvoiceId, [invoice], true, null, ct);
            }
            catch (BillingException error) when (error.Code == "EVENT_PAYMENT_ALREADY_COLLECTED")
            {
                // Kept as collected. When only a part arrived, its QR must not take the rest of the fee any more.
                await CloseAsync(invoice, ct);
            }
            catch (BillingException error)
            {
                refused ??= error;
            }
        }
        if (refused is not null)
            throw refused;
        await UnchangedAsync();
        return MediatR.Unit.Value;
    }

    private async Task CloseAsync(Invoice invoice, CancellationToken ct)
    {
        foreach (var intent in (await storePaymentStore.InvoiceIntentsAsync(invoice.InvoiceId, ct)).Where(i => i.Status is PaymentIntentStatus.CREATED or PaymentIntentStatus.PENDING).ToArray())
        {
            try
            {
                await settlement.RefreshAsync(intent, ct, over: true);
            }
            catch (BillingException)
            {
                // PayOS cannot answer now: the synchronization worker closes the link at the deadline.
            }
        }
    }

    /// <summary>All of these invoices or none.</summary>
    private async Task CancelAsync(Guid operation, IReadOnlyList<Invoice> invoices, bool keepCollected, Func<Task>? unchanged, CancellationToken ct)
    {
        var closures = new Dictionary<Guid, VerifiedCheckoutClosure>();
        foreach (var invoice in invoices.OrderBy(i => i.InvoiceId))
            closures[invoice.InvoiceId] = await cancellation.PrepareUnpaidAsync(invoice, ct, "EVENT", verifyClosed: true);
        await storePaymentStore.InRequestAsync(operation, async () =>
        {
            if (unchanged is not null)
                await unchanged();
            foreach (var id in closures.Keys.Order())
                await storePaymentStore.LockInvoiceAsync(id, ct);
            // Source creation is serialized by Community's event lock; reload invoice state after financial locks.
            foreach (var id in closures.Keys.Order())
            {
                var invoice = await settlement.InvoiceAsync(id, ct);
                if (keepCollected && Collected(invoice))
                    continue;
                await cancellation.ApplyClosureAsync(invoice, closures[id], ct, "EVENT");
                if (invoice.Status == InvoiceStatus.VOID)
                    continue;
                var history = InvoiceRules.Transition(invoice, InvoiceStatus.VOID, invoice.Version, Now, ActorType.SYSTEM, null, "Unpaid event registration cancelled");
                storePaymentSettlementStore.AddTransition(history, InvoiceEvents.Changed(invoice, history));
            }
            await storePaymentStore.SaveAsync(ct);
            return true;
        }, ct);
    }

    private static bool Collected(Invoice invoice) => invoice.Status == InvoiceStatus.PAID || invoice.PaidAmount > 0;
}
