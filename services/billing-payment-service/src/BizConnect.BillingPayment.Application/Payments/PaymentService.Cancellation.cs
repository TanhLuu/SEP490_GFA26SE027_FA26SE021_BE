using BizConnect.BillingPayment.Application.Configuration;
using BizConnect.BillingPayment.Application.Invoices;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.Domain.Policies;

namespace BizConnect.BillingPayment.Application.Payments;

public sealed partial class PaymentService
{
    public async Task ReconcileEventFeeAsync(Guid tenant, Guid registration, BillingServiceActor caller, CancellationToken ct)
    {
        caller.EventFeeCaller(tenant, "billing.event-fee.read");
        var invoices = await store.EventFeeInvoicesAsync(tenant, [registration], ct);
        foreach (var invoice in invoices)
        {
            var intents = await store.InvoiceIntentsAsync(invoice.InvoiceId, ct);
            foreach (var intent in intents.Where(i => i.Status is PaymentIntentStatus.CREATED or PaymentIntentStatus.PENDING).ToArray())
            {
                var destination = await destinations.ResolveAsync(intent, ct);
                var state = await payOs.QueryAsync(destination, OrderCode(intent), ct);
                await Settle(intent.ClientRequestId, VerifiedPayment.FromPayOs(destination.ClientId, state), false, ct);
            }
        }
    }
    public async Task CancelEventFeesAsync(Guid tenant, Guid operation, IReadOnlyList<Guid> registrations,
        BillingServiceActor caller, CancellationToken ct)
    {
        caller.EventFeeCaller(tenant, "billing.event-fee.create");
        BillingActor.Require(operation != Guid.Empty && registrations.Count is > 0 and <= 10000 && !registrations.Contains(Guid.Empty),
            400, "INVALID_EVENT_CANCELLATION");
        await store.InRequestAsync(operation, async () =>
        {
            var known = await store.EventFeeInvoicesAsync(tenant, registrations, ct);
            foreach (var id in known.Select(i => i.InvoiceId).Order()) await store.LockInvoiceAsync(id, ct);
            // Source creation is serialized by Community's event lock; reload invoice state after financial locks.
            foreach (var row in known.OrderBy(i => i.InvoiceId))
            {
                var invoice = await Invoice(row.InvoiceId, ct);
                BillingActor.Require(invoice.PayerType == PayerType.COMPANY && invoice.PayeeType == PayeeType.TENANT && invoice.PayeeId == tenant,
                    409, "EVENT_INVOICE_SOURCE_MISMATCH");
                BillingActor.Require(invoice.PaidAmount == 0 && invoice.Status != InvoiceStatus.PAID,
                    409, "EVENT_PAYMENT_ALREADY_COLLECTED");
                foreach (var intent in await store.InvoiceIntentsAsync(invoice.InvoiceId, ct))
                {
                    // Failed intents are queried too: a local failure is not evidence that no bank transfer occurred.
                    var destination = await destinations.ResolveAsync(intent, ct);
                    var state = await payOs.QueryAsync(destination, OrderCode(intent), ct);
                    ValidateCancellation(intent, state);
                    if (state.Status is not ("CANCELLED" or "EXPIRED"))
                    {
                        state = await payOs.CancelAsync(destination, OrderCode(intent), ct);
                        ValidateCancellation(intent, state);
                    }
                    BillingActor.Require(state.Status is "CANCELLED" or "EXPIRED", 409, "EVENT_PAYMENT_CANCELLATION_PENDING");
                    intent.Status = state.Status == "EXPIRED" ? PaymentIntentStatus.EXPIRED : PaymentIntentStatus.CANCELLED;
                    intent.ProviderStatus = state.Status; intent.ProviderAmountPaid = state.AmountPaid; intent.UpdatedAt = Now;
                    intent.ProviderSyncedAt = Now; if (state.Details is not null) CaptureDetails(intent, state.Details);
                }
                if (invoice.Status == InvoiceStatus.VOID) continue;
                var history = InvoiceRules.Transition(invoice, InvoiceStatus.VOID, invoice.Version, Now,
                    ActorType.SYSTEM, null, "Unpaid event registration cancelled");
                store.AddTransition(history, InvoiceEvents.Changed(invoice, history));
            }
            await store.SaveAsync(ct);
            return true;
        }, ct);
    }
    public async Task<PaymentCancellationView> CancelPlatformAsync(Guid tenant, Guid subscription, Guid invoiceId,
        CancelPlatformPayment request, BillingServiceActor caller, CancellationToken ct)
    {
        caller.PlatformCaller(tenant, "billing.platform-subscription.cancel");
        return await CancelSourceAsync(tenant, subscription, invoiceId, request, null, ct);
    }
    public Task<PaymentCancellationView> CancelMembershipAsync(Guid tenant, Guid source, Guid company, Guid invoiceId,
        CancelPlatformPayment request, BillingServiceActor caller, CancellationToken ct)
    {
        caller.MembershipCaller(tenant, "billing.membership-fee.cancel");
        BillingActor.Require(company != Guid.Empty, 400, "INVALID_COMPANY_ID");
        return CancelSourceAsync(tenant, source, invoiceId, request, company, ct);
    }
    private async Task<PaymentCancellationView> CancelSourceAsync(Guid tenant, Guid subscription, Guid invoiceId,
        CancelPlatformPayment request, Guid? company, CancellationToken ct)
    {
        BillingActor.Require(request.ClientRequestId != Guid.Empty && !string.IsNullOrWhiteSpace(request.Reason) && request.Reason.Length <= 2000,
            400, "INVALID_SUBSCRIPTION_CANCELLATION");
        return await store.InRequestAsync(request.ClientRequestId, async () =>
        {
            await store.LockInvoiceAsync(invoiceId, ct);
            var invoice = await Invoice(invoiceId, ct);
            var sameSource = invoice.SourceId == subscription && invoice.TenantId == tenant && (company is null
                ? invoice.SourceType == InvoiceSourceType.PLATFORM_SUBSCRIPTION && invoice.PayerType == PayerType.TENANT && invoice.PayerId == tenant && invoice.PayeeType == PayeeType.PLATFORM && invoice.PayeeId is null
                : invoice.SourceType == InvoiceSourceType.MEMBERSHIP_FEE && invoice.PayerType == PayerType.COMPANY && invoice.PayerId == company && invoice.PayeeType == PayeeType.TENANT && invoice.PayeeId == tenant);
            BillingActor.Require(sameSource, 403, company is null ? "PLATFORM_PAYMENT_SOURCE_MISMATCH" : "MEMBERSHIP_PAYMENT_SOURCE_MISMATCH");
            BillingActor.Require(invoice.PaidAmount == 0 && invoice.Status != InvoiceStatus.PAID,
                409, "SUBSCRIPTION_PAYMENT_ALREADY_COLLECTED");
            var knownIntents = await store.InvoiceIntentsAsync(invoice.InvoiceId, ct);
            var alreadyClosed = invoice.Status == InvoiceStatus.VOID && knownIntents.All(i =>
                i.Status is PaymentIntentStatus.CANCELLED or PaymentIntentStatus.EXPIRED && i.ProviderAmountPaid == 0 && i.ProviderSyncedAt is not null);
            if (!alreadyClosed) await CloseUnpaidCheckoutsAsync(invoice, ct);
            if (invoice.Status != InvoiceStatus.VOID)
            {
                var history = InvoiceRules.Transition(invoice, InvoiceStatus.VOID, invoice.Version, Now, ActorType.SYSTEM, null, request.Reason.Trim());
                store.AddTransition(history, InvoiceEvents.Changed(invoice, history));
            }
            await store.SaveAsync(ct);
            return new PaymentCancellationView(invoice.InvoiceId, invoice.Status);
        }, ct);
    }
    // The caller owns the invoice transaction/lock. Payment and Invoice stores share the scoped DbContext.
    public Task CloseReceivableInvoiceAsync(Invoice invoice, CancellationToken ct)
    {
        PaymentRules.Receiver(actor.Identity, invoice);
        return CloseUnpaidCheckoutsAsync(invoice, ct);
    }
    private async Task CloseUnpaidCheckoutsAsync(Invoice invoice, CancellationToken ct)
    {
        BillingActor.Require(invoice.PaidAmount == 0, 409, "SUBSCRIPTION_PAYMENT_ALREADY_COLLECTED");
        foreach (var intent in await store.InvoiceIntentsAsync(invoice.InvoiceId, ct))
        {
            BillingActor.Require(intent.Status != PaymentIntentStatus.SUCCEEDED && !(intent.ProviderAmountPaid > 0),
                409, "SUBSCRIPTION_PAYMENT_ALREADY_COLLECTED");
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
            intent.ProviderStatus = state.Status; intent.ProviderAmountPaid = state.AmountPaid; intent.UpdatedAt = Now;
            intent.ProviderSyncedAt = Now; if (state.Details is not null) CaptureDetails(intent, state.Details);
        }
    }
    private static void ValidateCancellation(PaymentIntent intent, PayOsPaymentState state, string source = "EVENT")
    {
        BillingActor.Require(state.OrderCode == OrderCode(intent) && state.Amount == intent.RequestedAmount, 409, "PAYOS_RESULT_MISMATCH");
        BillingActor.Require(state.AmountPaid == 0 && state.Status != "PAID", 409, source + "_PAYMENT_ALREADY_COLLECTED");
        BillingActor.Require(state.Status is "PENDING" or "PROCESSING" or "CANCELLED" or "EXPIRED", 409, source + "_PAYMENT_CANCELLATION_PENDING");
    }
}
