using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Application.IntegrationEvents;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.Domain.Policies;
using static BizConnect.BillingPayment.Application.Features.Payments.PaymentProviderRules;

namespace BizConnect.BillingPayment.Application.Features.Payments;

/// <summary>Closing the open PayOS checkouts of an unpaid invoice before it is voided.</summary>
public sealed class PaymentCancellationActions(IPaymentStore store, IPaymentSettlementStore settlement, IPayOsClient payOs, IBillingActor actor,
    TimeProvider clock, PaymentDestinationActions destinations, PaymentSettlementActions payments)
{
    private DateTimeOffset Now => InvoiceRules.Utc(clock.GetUtcNow());

    /// <summary>The receiver voids its invoice: only the receiver may, and every checkout must be confirmed closed at PayOS.</summary>
    public Task<VerifiedCheckoutClosure> PrepareReceivableAsync(Invoice invoice, CancellationToken ct)
    {
        PaymentRules.Receiver(actor.Identity, invoice);
        return PrepareUnpaidAsync(invoice, ct);
    }

    /// <summary>A checkout PayOS already confirmed closed without money; it can no longer be paid.</summary>
    private static bool ConfirmedClosed(PaymentIntent intent) =>
        intent.Status is PaymentIntentStatus.CANCELLED or PaymentIntentStatus.EXPIRED && intent.ProviderAmountPaid == 0 && intent.ProviderSyncedAt is not null;

    public async Task<VerifiedCheckoutClosure> PrepareUnpaidAsync(Invoice invoice, CancellationToken ct, string prefix = "SUBSCRIPTION", bool verifyClosed = false)
    {
        BillingActor.Require(invoice.PaidAmount == 0 && invoice.Status != InvoiceStatus.PAID, 409, prefix + "_PAYMENT_ALREADY_COLLECTED");
        var version = invoice.Version;
        var observations = new List<CheckoutClosure>();
        foreach (var intent in await store.InvoiceIntentsAsync(invoice.InvoiceId, ct))
        {
            var identity = CheckoutClosure.Capture(intent, null);
            BillingActor.Require(intent.Status != PaymentIntentStatus.SUCCEEDED && !(intent.ProviderAmountPaid > 0), 409, prefix + "_PAYMENT_ALREADY_COLLECTED");
            if (ConfirmedClosed(intent) && !verifyClosed)
            {
                observations.Add(identity);
                continue;
            }
            var destination = await destinations.ResolveAsync(intent, ct);
            PayOsPaymentState state;
            try
            {
                state = await payOs.QueryAsync(destination, OrderCode(intent), ct);
            }
            catch (BillingException missing) when (ConfirmedMissing(intent, missing))
            {
                BillingActor.Require(CreationSettled(intent, Now), 409, prefix + "_PAYMENT_CANCELLATION_PENDING");
                state = MissingOrder(intent, "CANCELLED");
            }
            ValidateCancellation(intent, state, prefix);
            if (state.Status is not ("CANCELLED" or "EXPIRED"))
            {
                state = await payOs.CancelAsync(destination, OrderCode(intent), ct);
                ValidateCancellation(intent, state, prefix);
            }
            BillingActor.Require(state.Status is "CANCELLED" or "EXPIRED", 409, prefix + "_PAYMENT_CANCELLATION_PENDING");
            observations.Add(identity with { State = state });
        }
        return new(invoice.InvoiceId, version, observations);
    }

    /// <summary>Only local work here. The caller holds the invoice lock and saves evidence/history atomically.</summary>
    public async Task ApplyClosureAsync(Invoice invoice, VerifiedCheckoutClosure closure, CancellationToken ct, string prefix = "SUBSCRIPTION")
    {
        BillingActor.Require(invoice.InvoiceId == closure.InvoiceId && (invoice.Version == closure.Version || invoice.Status == InvoiceStatus.VOID), 409, "CONCURRENCY_CONFLICT");
        BillingActor.Require(invoice.PaidAmount == 0 && invoice.Status != InvoiceStatus.PAID, 409, prefix + "_PAYMENT_ALREADY_COLLECTED");
        var current = await store.InvoiceIntentsAsync(invoice.InvoiceId, ct);
        BillingActor.Require(current.Count == closure.Attempts.Count, 409, prefix + "_PAYMENT_CANCELLATION_PENDING");
        var evidence = closure.Attempts.ToDictionary(x => x.IntentId);
        foreach (var intent in current)
        {
            BillingActor.Require(evidence.TryGetValue(intent.PaymentIntentId, out var observed) && observed.Matches(intent), 409, "CONCURRENCY_CONFLICT");
            BillingActor.Require(intent.Status != PaymentIntentStatus.SUCCEEDED && !(intent.ProviderAmountPaid > 0), 409, prefix + "_PAYMENT_ALREADY_COLLECTED");
            if (observed!.State is not { } state)
            {
                BillingActor.Require(ConfirmedClosed(intent), 409, prefix + "_PAYMENT_CANCELLATION_PENDING");
                continue;
            }
            ValidateCancellation(intent, state, prefix);
            BillingActor.Require(state.Status is "CANCELLED" or "EXPIRED", 409, prefix + "_PAYMENT_CANCELLATION_PENDING");
            intent.Status = state.Status == "EXPIRED" ? PaymentIntentStatus.EXPIRED : PaymentIntentStatus.CANCELLED;
            intent.ProviderStatus = state.Status;
            intent.ProviderAmountPaid = state.AmountPaid;
            intent.UpdatedAt = Now;
            intent.ProviderSyncedAt = Now;
            if (state.Details is not null)
                CaptureDetails(intent, state.Details);
        }
    }

    /// <summary>The source service cancels its obligation: the platform subscription when <paramref name="company"/> is null, else a membership fee.</summary>
    public async Task<PaymentCancellationView> CancelSourceAsync(Guid tenant, Guid subscription, Guid invoiceId, CancelPlatformPayment request, Guid? company, CancellationToken ct)
    {
        BillingActor.Require(request.ClientRequestId != Guid.Empty && !string.IsNullOrWhiteSpace(request.Reason) && request.Reason.Length <= 2000, 400, "INVALID_SUBSCRIPTION_CANCELLATION");
        void Source(Invoice invoice)
        {
            var same = invoice.SourceId == subscription && invoice.TenantId == tenant && (company is null
                ? invoice.SourceType == InvoiceSourceType.PLATFORM_SUBSCRIPTION && invoice.PayerType == PayerType.TENANT && invoice.PayerId == tenant && invoice.PayeeType == PayeeType.PLATFORM && invoice.PayeeId is null
                : invoice.SourceType == InvoiceSourceType.MEMBERSHIP_FEE && invoice.PayerType == PayerType.COMPANY && invoice.PayerId == company && invoice.PayeeType == PayeeType.TENANT && invoice.PayeeId == tenant);
            BillingActor.Require(same, 403, company is null ? "PLATFORM_PAYMENT_SOURCE_MISMATCH" : "MEMBERSHIP_PAYMENT_SOURCE_MISMATCH");
        }
        var before = await payments.InvoiceAsync(invoiceId, ct);
        Source(before);
        var closure = await PrepareUnpaidAsync(before, ct);
        return await store.InRequestAsync(request.ClientRequestId, async () =>
        {
            await store.LockInvoiceAsync(invoiceId, ct);
            var invoice = await payments.InvoiceAsync(invoiceId, ct);
            Source(invoice);
            await ApplyClosureAsync(invoice, closure, ct);
            if (invoice.Status != InvoiceStatus.VOID)
            {
                var history = InvoiceRules.Transition(invoice, InvoiceStatus.VOID, invoice.Version, Now, ActorType.SYSTEM, null, request.Reason.Trim());
                settlement.AddTransition(history, InvoiceEvents.Changed(invoice, history));
            }
            await store.SaveAsync(ct);
            return new PaymentCancellationView(invoice.InvoiceId, invoice.Status);
        }, ct);
    }
}
