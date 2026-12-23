using System.Text.Json;
using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Application.IntegrationEvents;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.Domain.Policies;
using static BizConnect.BillingPayment.Application.Features.Payments.PaymentProviderRules;

namespace BizConnect.BillingPayment.Application.Features.Payments;

/// <summary>Applying a verified provider result to an intent and its invoice, and asking PayOS for the current result.</summary>
public sealed class PaymentSettlementActions(IPaymentStore store, IPaymentSettlementStore settlement, IPayOsClient payOs, TimeProvider clock,
    PaymentDestinationActions destinations)
{
    private DateTimeOffset Now => InvoiceRules.Utc(clock.GetUtcNow());

    public async Task<Invoice> InvoiceAsync(Guid id, CancellationToken ct) =>
        await store.InvoiceAsync(id, ct) ?? throw new BillingException(404, "INVOICE_NOT_FOUND");

    /// <summary>Queries PayOS for the intent and settles the answer. A checkout past its deadline, or whose purchase is
    /// <paramref name="over"/>, is closed at PayOS first unless it was paid in full.</summary>
    public async Task<PaymentIntentView> RefreshAsync(PaymentIntent intent, CancellationToken ct, bool over = false)
    {
        BillingActor.Require(await destinations.ProviderAsync(intent, ct) == PaymentProvider.PAYOS, 422, "PAYMENT_CHANNEL_UNAVAILABLE");
        var destination = await destinations.ResolveAsync(intent, ct);
        var invoice = await InvoiceAsync(intent.InvoiceId, ct);
        var state = await StateAsync(intent, invoice, destination, ct);
        if ((over || invoice.DueAt <= Now) && invoice.PaidAmount == 0 && state.AmountPaid < state.Amount && state.Status is "PENDING" or "PROCESSING" or "UNDERPAID")
        {
            BillingActor.Require(state.OrderCode == OrderCode(intent) && state.Amount == intent.RequestedAmount, 409, "PAYOS_RESULT_MISMATCH");
            try
            {
                state = await payOs.CancelAsync(destination, OrderCode(intent), ct);
            }
            catch (BillingException) when (state.AmountPaid > 0)
            {
                // The part already received is still recorded below; the next check asks PayOS to close the link again.
            }
        }
        return await SettleAsync(intent.ClientRequestId, VerifiedPayment.FromPayOs(destination.ClientId, state), false, ct);
    }

    /// <summary>The state at PayOS. An order PayOS never had counts as expired once its deadline has passed; before that the
    /// payer may still open it, so the answer stays an error.</summary>
    public async Task<PayOsPaymentState> StateAsync(PaymentIntent intent, Invoice invoice, PayOsDestination destination, CancellationToken ct)
    {
        try
        {
            return await payOs.QueryAsync(destination, OrderCode(intent), ct);
        }
        catch (BillingException missing) when (ConfirmedMissing(intent, missing) && CreationSettled(intent, Now) && (intent.Status != PaymentIntentStatus.CREATED || invoice.DueAt <= Now))
        {
            return MissingOrder(intent, intent.Status == PaymentIntentStatus.CANCELLED ? "CANCELLED" : "EXPIRED");
        }
    }

    public async Task<PaymentIntentView> SettleAsync(Guid requestId, VerifiedPayment result, bool notification, CancellationToken ct)
    {
        var closures = await ObserveOtherClosuresAsync(requestId, result, ct);
        return await store.InRequestAsync(requestId, async () =>
        {
            var intent = await store.ByRequestAsync(requestId, ct) ?? throw new BillingException(404, "PAYMENT_INTENT_NOT_FOUND");
            await store.LockInvoiceAsync(intent.InvoiceId, ct);
            var invoice = await InvoiceAsync(intent.InvoiceId, ct);
            BillingActor.Require(result.Merchant == intent.DestinationReferenceSnapshot && result.OrderId == intent.ProviderReference && result.RequestVerified && result.Amount == intent.RequestedAmount, 409, result.Provider + "_RESULT_MISMATCH");
            if (notification && await settlement.WebhookAsync(result.Provider, result.EventId, ct) is not null)
                return PaymentRules.View(intent);
            intent.ProviderStatus = result.ProviderStatus;
            intent.ProviderSyncedAt = Now;
            if (result.Details is not null)
                CaptureDetails(intent, result.Details);
            // A later response cannot erase already observed funds and make a purchase safe to void.
            intent.ProviderAmountPaid = result.ProviderAmountPaid is { } received ? Math.Max(intent.ProviderAmountPaid ?? 0, received) : intent.ProviderAmountPaid;
            intent.UpdatedAt = Now;
            if (result.Outcome == PaymentOutcome.Succeeded)
            {
                // A late bank transfer cannot resurrect a closed purchase or over-allocate an invoice.
                // Retain the verified provider facts for reconciliation instead of rolling them back.
                // Money on top of a paid checkout is only remembered: its transaction and receipt stay as they are.
                if (intent.Status == PaymentIntentStatus.SUCCEEDED && !(intent.ProviderAmountPaid > intent.RequestedAmount) || intent.Status is PaymentIntentStatus.CREATED or PaymentIntentStatus.PENDING && PaymentRules.Collectible(invoice.Status) && invoice.PaidAmount == 0 && intent.RequestedAmount == invoice.TotalAmount)
                    await AcceptPayment(intent, invoice, result, ct);
            }
            else if (result.Outcome == PaymentOutcome.Failed && intent.Status is PaymentIntentStatus.CREATED or PaymentIntentStatus.PENDING or PaymentIntentStatus.FAILED)
            {
                intent.Status = result.ProviderStatus switch
                {
                    "CANCELLED" => PaymentIntentStatus.CANCELLED,
                    "EXPIRED" => PaymentIntentStatus.EXPIRED,
                    _ => PaymentIntentStatus.FAILED
                };
                intent.UpdatedAt = Now;
            }
            if (result.Outcome == PaymentOutcome.Pending && intent.Status == PaymentIntentStatus.CREATED)
            {
                intent.Status = PaymentIntentStatus.PENDING;
                intent.UpdatedAt = Now;
            }
            // Part of the fee never pays it: past the deadline, once PayOS closed the link, the purchase ends and the receiver returns the money outside.
            var ended = result.ProviderStatus is "CANCELLED" or "EXPIRED"
                && (intent.ProviderAmountPaid == 0 || invoice.DueAt <= Now && intent.ProviderAmountPaid < intent.RequestedAmount);
            if (ended && intent.Status is PaymentIntentStatus.CANCELLED or PaymentIntentStatus.EXPIRED)
                await SynchronizeUnpaidCancellationAsync(invoice, intent, closures, ct);
            if (notification)
            {
                // Deliberately whitelist metadata, never retain signature, credentials, extraData or raw provider response.
                settlement.AddWebhook(new PaymentWebhookEvent { PaymentWebhookEventId = Guid.NewGuid(), ProviderCode = result.Provider, ProviderEventId = result.EventId, EventType = result.Provider.ToString().ToLowerInvariant() + ".payment.result", SignatureValid = true, ReceivedAt = Now, ProcessedAt = Now, Status = WebhookStatus.PROCESSED, Payload = JsonSerializer.Serialize(new { result.OrderId, result.TransactionId, Outcome = result.Outcome.ToString(), result.Amount }) });
            }
            await store.SaveAsync(ct);
            return PaymentRules.View(intent);
        }, ct);
    }

    // Provider I/O is completed before opening the settlement transaction. This evidence is
    // usable only if the same checkouts still exist after acquiring the invoice lock.
    private async Task<IReadOnlyDictionary<Guid, CheckoutClosure>> ObserveOtherClosuresAsync(Guid requestId, VerifiedPayment result, CancellationToken ct)
    {
        var observed = new Dictionary<Guid, CheckoutClosure>();
        if (result.ProviderStatus is not ("CANCELLED" or "EXPIRED") || (result.ProviderAmountPaid ?? result.Amount) >= result.Amount) return observed;
        var cancelled = await store.ByRequestAsync(requestId, ct) ?? throw new BillingException(404, "PAYMENT_INTENT_NOT_FOUND");
        BillingActor.Require(result.Merchant == cancelled.DestinationReferenceSnapshot && result.OrderId == cancelled.ProviderReference && result.RequestVerified && result.Amount == cancelled.RequestedAmount, 409, result.Provider + "_RESULT_MISMATCH");
        var invoice = await InvoiceAsync(cancelled.InvoiceId, ct);
        if (invoice.Status != InvoiceStatus.ISSUED || invoice.PaidAmount != 0) return observed;
        var others = (await store.InvoiceIntentsAsync(invoice.InvoiceId, ct)).Where(i => i.PaymentIntentId != cancelled.PaymentIntentId).ToArray();
        if (others.Any(i => i.Status is PaymentIntentStatus.CREATED or PaymentIntentStatus.PENDING or PaymentIntentStatus.SUCCEEDED || i.ProviderAmountPaid > 0)) return observed;
        foreach (var other in others)
        {
            var identity = CheckoutClosure.Capture(other, null);
            var destination = await destinations.ResolveAsync(other, ct);
            var state = await StateAsync(other, invoice, destination, ct);
            BillingActor.Require(state.OrderCode == OrderCode(other) && state.Amount == other.RequestedAmount, 409, "PAYOS_RESULT_MISMATCH");
            if (state.AmountPaid != 0 || state.Status is not ("CANCELLED" or "EXPIRED")) return new Dictionary<Guid, CheckoutClosure>();
            observed.Add(identity.IntentId, identity with { State = state });
        }
        return observed;
    }

    // Runs under the settlement invoice lock. A provider cancellation ends its unpaid purchase,
    // but must never close a newer checkout or discard money received on another attempt.
    private async Task SynchronizeUnpaidCancellationAsync(Invoice invoice, PaymentIntent cancelled, IReadOnlyDictionary<Guid, CheckoutClosure> observations, CancellationToken ct)
    {
        if (invoice.SourceType is not (InvoiceSourceType.MEMBERSHIP_FEE or InvoiceSourceType.PLATFORM_SUBSCRIPTION or InvoiceSourceType.EVENT_FEE) || invoice.Status != InvoiceStatus.ISSUED || invoice.PaidAmount != 0)
            return;
        var others = (await store.InvoiceIntentsAsync(invoice.InvoiceId, ct)).Where(i => i.PaymentIntentId != cancelled.PaymentIntentId).ToArray();
        if (others.Any(i => i.Status is PaymentIntentStatus.CREATED or PaymentIntentStatus.PENDING or PaymentIntentStatus.SUCCEEDED || i.ProviderAmountPaid > 0))
            return;
        if (others.Length != observations.Count || others.Any(other => !observations.TryGetValue(other.PaymentIntentId, out var row) || !row.Matches(other))) return;
        foreach (var other in others)
        {
            var state = observations[other.PaymentIntentId].State!;
            other.Status = state.Status == "EXPIRED" ? PaymentIntentStatus.EXPIRED : PaymentIntentStatus.CANCELLED;
            other.ProviderStatus = state.Status;
            other.ProviderAmountPaid = state.AmountPaid;
            other.UpdatedAt = Now;
            other.ProviderSyncedAt = Now;
            if (state.Details is not null)
                CaptureDetails(other, state.Details);
        }
        var history = InvoiceRules.Transition(invoice, InvoiceStatus.VOID, invoice.Version, Now, ActorType.SYSTEM, null,
            cancelled.ProviderAmountPaid > 0 ? "PayOS checkout ended without the full amount" : "PayOS confirmed closure of unpaid checkout");
        settlement.AddTransition(history, InvoiceEvents.Changed(invoice, history));
    }

    private async Task AcceptPayment(PaymentIntent intent, Invoice invoice, VerifiedPayment result, CancellationToken ct)
    {
        var mismatch = result.Provider + "_RESULT_MISMATCH";
        BillingActor.Require(!string.IsNullOrWhiteSpace(result.TransactionId) && result.TransactionId.Length <= 150, 409, mismatch);
        var transactionId = result.TransactionId!;
        await settlement.LockProviderTransactionAsync(transactionId, ct);
        var previous = await settlement.TransactionAsync(transactionId, ct);
        if (previous is not null)
        {
            BillingActor.Require(previous.InvoiceId == invoice.InvoiceId && previous.PaymentIntentId == intent.PaymentIntentId && previous.Amount == intent.RequestedAmount && previous.Status == PaymentTransactionStatus.SUCCEEDED && intent.Status == PaymentIntentStatus.SUCCEEDED, 409, result.Provider + "_TRANSACTION_REPLAY_CONFLICT");
            if (result.OccurredAt is { } providerTime)
            {
                var occurredAt = InvoiceRules.Utc(providerTime);
                BillingActor.Require(occurredAt >= intent.CreatedAt.AddMinutes(-5) && occurredAt <= Now.AddMinutes(5), 409, "PAYOS_RESULT_TIME_INVALID");
                var changedTime = previous.OccurredAt != occurredAt;
                previous.OccurredAt = occurredAt;
                if (changedTime)
                    await store.SaveAsync(ct);
                if (invoice.Status == InvoiceStatus.PAID && intent.RequestedAmount == invoice.TotalAmount && invoice.PaidAt != occurredAt)
                {
                    invoice.PaidAt = occurredAt;
                    invoice.UpdatedAt = Now;
                    var corrected = new InvoiceStatusHistory
                    {
                        InvoiceStatusHistoryId = Guid.NewGuid(),
                        InvoiceId = invoice.InvoiceId,
                        FromStatus = invoice.Status,
                        ToStatus = invoice.Status,
                        ChangedByType = ActorType.SYSTEM,
                        ChangedAt = Now,
                        Reason = "Payment time reconciled with verified PayOS bank transaction"
                    };
                    settlement.AddTransition(corrected, InvoiceEvents.Changed(invoice, corrected));
                }
            }
            if (invoice.Status == InvoiceStatus.PAID)
                await EnsureReceiptAsync(invoice, intent, previous, ct);
            return;
        }
        BillingActor.Require(intent.Status is PaymentIntentStatus.CREATED or PaymentIntentStatus.PENDING, 409, "PAYMENT_INTENT_TERMINAL_CONFLICT");
        BillingActor.Require(PaymentRules.Collectible(invoice.Status) && invoice.PaidAmount == 0 && intent.RequestedAmount == invoice.TotalAmount, 409, "PAYMENT_OVERPAYMENT_OR_INVOICE_CLOSED");
        var received = await settlement.ReceivedAsync(invoice.InvoiceId, ct);
        BillingActor.Require(received == invoice.PaidAmount, 409, "INVOICE_PAYMENT_INVARIANT_VIOLATION");
        // Preserve the provider transaction time separately from the time of verification.
        var occurred = result.OccurredAt ?? throw new BillingException(503, "PAYOS_TRANSACTION_TIME_UNAVAILABLE");
        BillingActor.Require(occurred >= intent.CreatedAt.AddMinutes(-5) && occurred <= Now.AddMinutes(5), 409, result.Provider + "_RESULT_TIME_INVALID");
        var transaction = new PaymentTransaction
        {
            PaymentTransactionId = Guid.NewGuid(),
            InvoiceId = invoice.InvoiceId,
            PaymentIntentId = intent.PaymentIntentId,
            PayoutAccountId = intent.PayoutAccountId,
            ProviderTransactionId = transactionId,
            TransactionType = TransactionType.PAYMENT,
            Amount = intent.RequestedAmount,
            Status = PaymentTransactionStatus.SUCCEEDED,
            OccurredAt = InvoiceRules.Utc(occurred),
            VerifiedAt = Now,
            CreatedAt = Now
        };
        settlement.AddTransaction(transaction);
        var from = invoice.Status;
        invoice.PaidAmount = received + transaction.Amount;
        invoice.Status = InvoiceStatus.PAID;
        invoice.PaidAt = InvoiceRules.Utc(occurred);
        invoice.UpdatedAt = Now;
        intent.Status = PaymentIntentStatus.SUCCEEDED;
        intent.UpdatedAt = Now;
        await EnsureReceiptAsync(invoice, intent, transaction, ct);
        var history = new InvoiceStatusHistory
        {
            InvoiceStatusHistoryId = Guid.NewGuid(),
            InvoiceId = invoice.InvoiceId,
            FromStatus = from,
            ToStatus = invoice.Status,
            ChangedByType = ActorType.PROVIDER,
            ChangedById = null,
            Reason = "Verified " + result.Provider + " payment",
            ChangedAt = Now
        };
        settlement.AddTransition(history, InvoiceEvents.Changed(invoice, history));
    }

    private async Task EnsureReceiptAsync(Invoice invoice, PaymentIntent intent, PaymentTransaction payment, CancellationToken ct)
    {
        if (await settlement.ReceiptByTransactionAsync(payment.PaymentTransactionId, ct) is not null)
            return;
        settlement.AddReceipt(FinancialLifecycle.FinancialRules.AutomaticReceipt(invoice, payment, intent.InvoiceId, Now));
    }
}
