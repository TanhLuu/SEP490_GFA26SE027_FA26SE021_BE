using BizConnect.BillingPayment.Application.Features.Payments;
using BizConnect.BillingPayment.Application.IntegrationEvents;
using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.Domain.Policies;
using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using MediatR;
using static BizConnect.BillingPayment.Application.Features.Payments.PaymentProviderRules;

namespace BizConnect.BillingPayment.Application.Features.Payments.Commands.PaymentSettle;
public sealed class PaymentSettleCommandHandler(MediatR.IMediator mediator, IPaymentStore storePaymentStore, IPaymentSettlementStore storePaymentSettlementStore, IPayOsClient payOs, TimeProvider clock, MediatR.IMediator destinations) : IRequestHandler<PaymentSettleCommand, PaymentIntentView>
{
    private DateTimeOffset Now => InvoiceRules.Utc(clock.GetUtcNow());

    public async Task<PaymentIntentView> Handle(PaymentSettleCommand command, CancellationToken ct)
    {
        var requestId = command.requestId;
        var result = command.result;
        var notification = command.notification;
        return await storePaymentStore.InRequestAsync(requestId, async () =>
        {
            var intent = await storePaymentStore.ByRequestAsync(requestId, ct) ?? throw new BillingException(404, "PAYMENT_INTENT_NOT_FOUND");
            await storePaymentStore.LockInvoiceAsync(intent.InvoiceId, ct);
            var invoice = await mediator.Send(new BizConnect.BillingPayment.Application.Features.Payments.Queries.PaymentInvoice.PaymentInvoiceQuery(intent.InvoiceId), ct);
            BillingActor.Require(result.Merchant == intent.DestinationReferenceSnapshot && result.OrderId == intent.ProviderReference && result.RequestVerified && result.Amount == intent.RequestedAmount, 409, result.Provider + "_RESULT_MISMATCH");
            if (notification && await storePaymentSettlementStore.WebhookAsync(result.Provider, result.EventId, ct)is not null)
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
                if (intent.Status == PaymentIntentStatus.SUCCEEDED || intent.Status is PaymentIntentStatus.CREATED or PaymentIntentStatus.PENDING && PaymentRules.Collectible(invoice.Status) && invoice.PaidAmount == 0 && intent.RequestedAmount == invoice.TotalAmount)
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

            if (result.ProviderStatus is "CANCELLED" or "EXPIRED" && intent.ProviderAmountPaid == 0 && intent.Status is PaymentIntentStatus.CANCELLED or PaymentIntentStatus.EXPIRED)
                await SynchronizeUnpaidCancellationAsync(invoice, intent, ct);
            if (notification)
            {
                // Deliberately whitelist metadata, never retain signature, credentials, extraData or raw provider response.
                storePaymentSettlementStore.AddWebhook(new PaymentWebhookEvent { PaymentWebhookEventId = Guid.NewGuid(), ProviderCode = result.Provider, ProviderEventId = result.EventId, EventType = result.Provider.ToString().ToLowerInvariant() + ".payment.result", SignatureValid = true, ReceivedAt = Now, ProcessedAt = Now, Status = WebhookStatus.PROCESSED, Payload = JsonSerializer.Serialize(new { result.OrderId, result.TransactionId, Outcome = result.Outcome.ToString(), result.Amount }) });
            }

            await storePaymentStore.SaveAsync(ct);
            return PaymentRules.View(intent);
        }, ct);
    }

    // Runs under the settlement invoice lock. A provider cancellation ends its unpaid purchase,
    // but must never close a newer checkout or discard money received on another attempt.
    private async Task SynchronizeUnpaidCancellationAsync(Invoice invoice, PaymentIntent cancelled, CancellationToken ct)
    {
        if (invoice.SourceType is not (InvoiceSourceType.MEMBERSHIP_FEE or InvoiceSourceType.PLATFORM_SUBSCRIPTION or InvoiceSourceType.EVENT_FEE) || invoice.Status != InvoiceStatus.ISSUED || invoice.PaidAmount != 0)
            return;
        var others = (await storePaymentStore.InvoiceIntentsAsync(invoice.InvoiceId, ct)).Where(i => i.PaymentIntentId != cancelled.PaymentIntentId).ToArray();
        if (others.Any(i => i.Status is PaymentIntentStatus.CREATED or PaymentIntentStatus.PENDING or PaymentIntentStatus.SUCCEEDED || i.ProviderAmountPaid > 0))
            return;
        foreach (var other in others)
        {
            var destination = await destinations.Send(new BizConnect.BillingPayment.Application.Features.Payments.Queries.PaymentDestinationResolve.PaymentDestinationResolveQuery(other), ct);
            var state = await payOs.QueryAsync(destination, OrderCode(other), ct);
            BillingActor.Require(state.OrderCode == OrderCode(other) && state.Amount == other.RequestedAmount, 409, "PAYOS_RESULT_MISMATCH");
            if (state.AmountPaid != 0 || state.Status is not ("CANCELLED" or "EXPIRED"))
                return;
            other.Status = state.Status == "EXPIRED" ? PaymentIntentStatus.EXPIRED : PaymentIntentStatus.CANCELLED;
            other.ProviderStatus = state.Status;
            other.ProviderAmountPaid = state.AmountPaid;
            other.UpdatedAt = Now;
            other.ProviderSyncedAt = Now;
            if (state.Details is not null)
                CaptureDetails(other, state.Details);
        }

        var history = InvoiceRules.Transition(invoice, InvoiceStatus.VOID, invoice.Version, Now, ActorType.SYSTEM, null, "PayOS confirmed closure of unpaid checkout");
        storePaymentSettlementStore.AddTransition(history, InvoiceEvents.Changed(invoice, history));
    }

    private async Task AcceptPayment(PaymentIntent intent, Invoice invoice, VerifiedPayment result, CancellationToken ct)
    {
        var mismatch = result.Provider + "_RESULT_MISMATCH";
        BillingActor.Require(!string.IsNullOrWhiteSpace(result.TransactionId) && result.TransactionId.Length <= 150, 409, mismatch);
        var transactionId = result.TransactionId!;
        await storePaymentSettlementStore.LockProviderTransactionAsync(transactionId, ct);
        var previous = await storePaymentSettlementStore.TransactionAsync(transactionId, ct);
        if (previous is not null)
        {
            BillingActor.Require(previous.PaymentIntentId == intent.PaymentIntentId && previous.Amount == intent.RequestedAmount && previous.Status == PaymentTransactionStatus.SUCCEEDED && intent.Status == PaymentIntentStatus.SUCCEEDED, 409, result.Provider + "_TRANSACTION_REPLAY_CONFLICT");
            if (result.OccurredAt is { } providerTime)
            {
                var occurredAt = InvoiceRules.Utc(providerTime);
                BillingActor.Require(occurredAt >= intent.CreatedAt.AddMinutes(-5) && occurredAt <= Now.AddMinutes(5), 409, "PAYOS_RESULT_TIME_INVALID");
                var changedTime = previous.OccurredAt != occurredAt;
                previous.OccurredAt = occurredAt;
                if (changedTime)
                    await storePaymentStore.SaveAsync(ct);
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
                    storePaymentSettlementStore.AddTransition(corrected, InvoiceEvents.Changed(invoice, corrected));
                }
            }

            if (invoice.Status == InvoiceStatus.PAID)
                await mediator.Send(new BizConnect.BillingPayment.Application.Features.Payments.Commands.PaymentEnsureReceipt.PaymentEnsureReceiptCommand(invoice, intent, previous), ct);
            return;
        }

        BillingActor.Require(intent.Status is PaymentIntentStatus.CREATED or PaymentIntentStatus.PENDING, 409, "PAYMENT_INTENT_TERMINAL_CONFLICT");
        BillingActor.Require(PaymentRules.Collectible(invoice.Status) && invoice.PaidAmount == 0 && intent.RequestedAmount == invoice.TotalAmount, 409, "PAYMENT_OVERPAYMENT_OR_INVOICE_CLOSED");
        var allocated = await storePaymentSettlementStore.AllocatedAsync(invoice.InvoiceId, ct);
        BillingActor.Require(allocated == invoice.PaidAmount, 409, "INVOICE_ALLOCATION_INVARIANT_VIOLATION");
        // Preserve the provider transaction time separately from the time of verification.
        var occurred = result.OccurredAt ?? throw new BillingException(503, "PAYOS_TRANSACTION_TIME_UNAVAILABLE");
        BillingActor.Require(occurred >= intent.CreatedAt.AddMinutes(-5) && occurred <= Now.AddMinutes(5), 409, result.Provider + "_RESULT_TIME_INVALID");
        var transaction = new PaymentTransaction
        {
            PaymentTransactionId = Guid.NewGuid(),
            PaymentIntentId = intent.PaymentIntentId,
            PaymentChannelId = intent.PaymentChannelId,
            ProviderTransactionId = transactionId,
            TransactionType = TransactionType.PAYMENT,
            Amount = intent.RequestedAmount,
            Status = PaymentTransactionStatus.SUCCEEDED,
            OccurredAt = InvoiceRules.Utc(occurred),
            VerifiedAt = Now,
            CreatedAt = Now
        };
        storePaymentSettlementStore.AddTransaction(transaction, new PaymentAllocation { PaymentAllocationId = Guid.NewGuid(), InvoiceId = invoice.InvoiceId, PaymentTransactionId = transaction.PaymentTransactionId, AllocatedAmount = transaction.Amount, AllocatedAt = Now });
        var from = invoice.Status;
        invoice.PaidAmount = allocated + transaction.Amount;
        invoice.Status = InvoiceStatus.PAID;
        invoice.PaidAt = InvoiceRules.Utc(occurred);
        invoice.UpdatedAt = Now;
        intent.Status = PaymentIntentStatus.SUCCEEDED;
        intent.UpdatedAt = Now;
        await mediator.Send(new BizConnect.BillingPayment.Application.Features.Payments.Commands.PaymentEnsureReceipt.PaymentEnsureReceiptCommand(invoice, intent, transaction), ct);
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
        storePaymentSettlementStore.AddTransition(history, InvoiceEvents.Changed(invoice, history));
    }
}
