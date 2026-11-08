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
    public Task CloseReceivableInvoiceAsync(Invoice invoice, CancellationToken ct)
    {
        PaymentRules.Receiver(actor.Identity, invoice);
        return CloseUnpaidCheckoutsAsync(invoice, ct);
    }

    /// <summary>A checkout PayOS already confirmed closed without money; it can no longer be paid.</summary>
    private static bool ConfirmedClosed(PaymentIntent intent) =>
        intent.Status is PaymentIntentStatus.CANCELLED or PaymentIntentStatus.EXPIRED && intent.ProviderAmountPaid == 0 && intent.ProviderSyncedAt is not null;

    public async Task CloseUnpaidCheckoutsAsync(Invoice invoice, CancellationToken ct)
    {
        BillingActor.Require(invoice.PaidAmount == 0, 409, "SUBSCRIPTION_PAYMENT_ALREADY_COLLECTED");
        foreach (var intent in await store.InvoiceIntentsAsync(invoice.InvoiceId, ct))
        {
            BillingActor.Require(intent.Status != PaymentIntentStatus.SUCCEEDED && !(intent.ProviderAmountPaid > 0), 409, "SUBSCRIPTION_PAYMENT_ALREADY_COLLECTED");
            if (ConfirmedClosed(intent))
                continue;
            var destination = await destinations.ResolveAsync(intent, ct);
            var state = await payOs.QueryAsync(destination, OrderCode(intent), ct);
            ValidateCancellation(intent, state, "SUBSCRIPTION");
            if (state.Status is not ("CANCELLED" or "EXPIRED"))
            {
                state = await payOs.CancelAsync(destination, OrderCode(intent), ct);
                ValidateCancellation(intent, state, "SUBSCRIPTION");
            }
            BillingActor.Require(state.Status is "CANCELLED" or "EXPIRED", 409, "SUBSCRIPTION_PAYMENT_CANCELLATION_PENDING");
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
        return await store.InRequestAsync(request.ClientRequestId, async () =>
        {
            await store.LockInvoiceAsync(invoiceId, ct);
            var invoice = await payments.InvoiceAsync(invoiceId, ct);
            var sameSource = invoice.SourceId == subscription && invoice.TenantId == tenant && (company is null ? invoice.SourceType == InvoiceSourceType.PLATFORM_SUBSCRIPTION && invoice.PayerType == PayerType.TENANT && invoice.PayerId == tenant && invoice.PayeeType == PayeeType.PLATFORM && invoice.PayeeId is null : invoice.SourceType == InvoiceSourceType.MEMBERSHIP_FEE && invoice.PayerType == PayerType.COMPANY && invoice.PayerId == company && invoice.PayeeType == PayeeType.TENANT && invoice.PayeeId == tenant);
            BillingActor.Require(sameSource, 403, company is null ? "PLATFORM_PAYMENT_SOURCE_MISMATCH" : "MEMBERSHIP_PAYMENT_SOURCE_MISMATCH");
            BillingActor.Require(invoice.PaidAmount == 0 && invoice.Status != InvoiceStatus.PAID, 409, "SUBSCRIPTION_PAYMENT_ALREADY_COLLECTED");
            var knownIntents = await store.InvoiceIntentsAsync(invoice.InvoiceId, ct);
            var alreadyClosed = invoice.Status == InvoiceStatus.VOID && knownIntents.All(ConfirmedClosed);
            if (!alreadyClosed)
                await CloseUnpaidCheckoutsAsync(invoice, ct);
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
