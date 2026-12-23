using System.Globalization;
using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.Domain.Policies;
using static BizConnect.BillingPayment.Application.Features.Payments.PaymentProviderRules;

namespace BizConnect.BillingPayment.Application.Features.Payments;

/// <summary>Opening a PayOS checkout for an invoice, or handing back the one still open for it.</summary>
public sealed class PaymentCheckoutActions(IPaymentStore store, IPaymentConfigurationStore configurations, IBillingActor actor, IPayOsRuntime payOsRuntime,
    IPayOsClient payOs, TimeProvider clock, IPaymentActivityGuard activity, PaymentDestinationActions destinations, PaymentSettlementActions settlement)
{
    private DateTimeOffset Now => InvoiceRules.Utc(clock.GetUtcNow());

    /// <summary>Member checkout when <paramref name="platformTenant"/> is null; otherwise the platform-subscription checkout of that source.</summary>
    public async Task<PaymentLaunch> CreateAsync(Guid invoiceId, CreatePaymentIntent request, Guid? platformTenant, Guid? platformSource, CancellationToken ct)
    {
        BillingActor.Require(invoiceId != Guid.Empty && request.ClientRequestId != Guid.Empty, 400, "INVALID_PAYMENT_REQUEST");
        PaymentRules.ReturnPath(request.ReturnPath);
        var prepared = await store.InRequestAsync(request.ClientRequestId, async () =>
        {
            await store.LockInvoiceAsync(invoiceId, ct);
            var invoice = await settlement.InvoiceAsync(invoiceId, ct);
            if (platformTenant is null)
                PaymentRules.Access(actor.Identity, invoice, true);
            else
                BillingActor.Require(invoice.SourceType == InvoiceSourceType.PLATFORM_SUBSCRIPTION && invoice.SourceId == platformSource && invoice.TenantId == platformTenant && invoice.PayerType == PayerType.TENANT && invoice.PayerId == platformTenant && invoice.PayeeType == PayeeType.PLATFORM && invoice.PayeeId == null, 403, "PLATFORM_PAYMENT_SOURCE_MISMATCH");
            var existing = await store.ByRequestAsync(request.ClientRequestId, ct);
            if (existing is not null)
            {
                BillingActor.Require(existing.InvoiceId == invoiceId, 409, "PAYMENT_REQUEST_CONFLICT");
                return (Intent: existing, Destination: (PayOsDestination?)null, New: false);
            }
            BillingActor.Require(invoice.SourceType != InvoiceSourceType.EVENT_FEE || invoice.DueAt is null || invoice.DueAt > Now, 409, "EVENT_PAYMENT_HOLD_EXPIRED");
            BillingActor.Require(invoice.DueAt is null || invoice.DueAt > Now, 409, "PAYMENT_DEADLINE_EXPIRED");
            // Owner-service reads are authoritative; an earlier intent still settles or replays normally.
            await activity.EnsureAsync(invoice, ct);
            var amount = PaymentRules.Payable(invoice);
            var attempts = await store.InvoiceIntentsAsync(invoiceId, ct);
            BillingActor.Require(!attempts.Any(i => i.Status != PaymentIntentStatus.SUCCEEDED && i.ProviderAmountPaid > 0), 409, "PAYMENT_REQUIRES_RECONCILIATION");
            var open = attempts.Where(i => i.Status is PaymentIntentStatus.CREATED or PaymentIntentStatus.PENDING).ToArray();
            BillingActor.Require(open.Length <= 1, 409, "PAYMENT_REQUIRES_RECONCILIATION");
            if (open.Length == 1)
                return (Intent: open[0], Destination: (PayOsDestination?)null, New: false);
            var platform = invoice.SourceType == InvoiceSourceType.PLATFORM_SUBSCRIPTION;
            if (!platform)
                BillingActor.Require(invoice.PayeeType == PayeeType.TENANT && invoice.PayeeId == invoice.TenantId, 422, "INVALID_PAYMENT_PAYEE");
            var account = await configurations.ActiveAccountAsync(platform ? null : invoice.PayeeId, ct);
            BillingActor.Require(account is not null, 422, platform ? "PAYOS_CHANNEL_NOT_ACTIVE" : "TENANT_PAYMENT_CONFIGURATION_NOT_AVAILABLE");
            var destination = await payOsRuntime.DestinationAsync(account!.MerchantId, BizConnect.BillingPayment.Application.Features.PayoutAccounts.PayoutReferences.Of(account.PayoutAccountId), ct);
            // Reject an untrusted browser origin before persisting a provider-order reservation.
            destination = payOsRuntime.ForBrowser(destination, request.ReturnOrigin);
            var intent = new PaymentIntent
            {
                PaymentIntentId = Guid.NewGuid(),
                InvoiceId = invoiceId,
                PayoutAccountId = account.PayoutAccountId,
                DestinationReferenceSnapshot = destination.ClientId,
                ClientRequestId = request.ClientRequestId,
                RequestedAmount = amount,
                Status = PaymentIntentStatus.CREATED,
                CreatedAt = Now,
                UpdatedAt = Now,
                ExpiresAt = invoice.DueAt is { } deadline ? DateTimeOffset.FromUnixTimeSeconds(deadline.ToUnixTimeSeconds()) : null
            };
            // A random JavaScript-safe order code (unique index on provider_reference).
            intent.ProviderReference = RandomOrderCode().ToString(CultureInfo.InvariantCulture);
            store.AddIntent(intent);
            await store.SaveAsync(ct);
            return (Intent: intent, Destination: (PayOsDestination?)destination, New: true);
        }, ct);
        if (!prepared.New)
        {
            var intent = prepared.Intent;
            if (intent.Status is not (PaymentIntentStatus.CREATED or PaymentIntentStatus.PENDING))
                return new(PaymentRules.View(intent));
            var invoice = await settlement.InvoiceAsync(invoiceId, ct);
            if (!PaymentRules.Collectible(invoice.Status))
                return new(PaymentRules.View(intent));
            // A stored link may have been cancelled on the PayOS page or expired there: always ask PayOS first, so
            // a dead link is never handed out again. A finished attempt is returned as such and the client starts anew.
            if (invoice.DueAt <= Now)
                return new(await settlement.RefreshAsync(intent, ct));
            var destination = await destinations.ResolveAsync(intent, ct);
            PayOsPaymentState state;
            try
            {
                state = await payOs.QueryAsync(destination, OrderCode(intent), ct);
            }
            catch (BillingException missing) when (intent.Status == PaymentIntentStatus.CREATED && ConfirmedMissing(intent, missing))
            {
                // The reservation survived an interrupted/failed create, but PayOS has no such order.
                // Retry the same order under the invoice lock; never allocate a second payable order.
                return await LaunchCreatedAsync(invoiceId, intent, destination, request, platformSource is not null, ct);
            }
            catch (BillingException unreachable) when (!string.IsNullOrWhiteSpace(intent.CheckoutUrl) && (unreachable.Status == 503 || unreachable.Code is "PAYOS_UNAVAILABLE" or "PAYOS_TIMEOUT" or "PAYOS_HTTP_ERROR"))
            {
                // PayOS cannot answer: nothing proves the link dead, and nobody can pay elsewhere meanwhile.
                return new(PaymentRules.View(intent), intent.CheckoutUrl);
            }
            var recovered = await settlement.SettleAsync(intent.ClientRequestId, VerifiedPayment.FromPayOs(destination.ClientId, state), false, ct);
            if (recovered.Status is not (PaymentIntentStatus.CREATED or PaymentIntentStatus.PENDING))
                return new(recovered);
            if (string.IsNullOrWhiteSpace(intent.CheckoutUrl) && !string.IsNullOrWhiteSpace(state.CheckoutUrl))
            {
                await store.InRequestAsync(intent.ClientRequestId, async () =>
                {
                    await store.LockInvoiceAsync(invoiceId, ct);
                    var current = (await store.ByRequestAsync(intent.ClientRequestId, ct))!;
                    current.CheckoutUrl = state.CheckoutUrl;
                    await store.SaveAsync(ct);
                    return true;
                }, ct);
            }
            intent = (await store.ByRequestAsync(intent.ClientRequestId, ct))!;
            return new(PaymentRules.View(intent), intent.Status is PaymentIntentStatus.CREATED or PaymentIntentStatus.PENDING ? intent.CheckoutUrl : null);
        }
        return await LaunchCreatedAsync(invoiceId, prepared.Intent, prepared.Destination!, request, platformSource is not null, ct);
    }

    /// <summary>Creates the reserved order outside the DB transaction, then reloads financial state under lock.</summary>
    private async Task<PaymentLaunch> LaunchCreatedAsync(Guid invoiceId, PaymentIntent intent, PayOsDestination destination, CreatePaymentIntent request, bool initial, CancellationToken ct)
    {
        string? payUrl = null;
        var redirected = false;
        PaymentIntentView? existing = null;
        CheckoutClosure? reservation = null;
        var order = await store.InRequestAsync(intent.ClientRequestId, async () =>
        {
            await store.LockInvoiceAsync(invoiceId, ct);
            var invoice = await settlement.InvoiceAsync(invoiceId, ct);
            BillingActor.Require(PaymentRules.Collectible(invoice.Status), 409, "INVOICE_NOT_PAYABLE");
            BillingActor.Require(invoice.SourceType != InvoiceSourceType.EVENT_FEE || invoice.DueAt is null || invoice.DueAt > Now, 409, "EVENT_PAYMENT_HOLD_EXPIRED");
            var current = (await store.ByRequestAsync(intent.ClientRequestId, ct))!;
            if (current.Status != PaymentIntentStatus.CREATED)
            {
                payUrl = current.CheckoutUrl;
                existing = PaymentRules.View(current);
                return (PayOsOrder?)null;
            }
            BillingActor.Require(invoice.DueAt is null || invoice.DueAt > Now, 409, "PAYMENT_DEADLINE_EXPIRED");
            await activity.EnsureAsync(invoice, ct);
            reservation = CheckoutClosure.Capture(current, null);
            return PayOsOrderOf(current, invoice);
        }, ct);
        if (order is null) return new(existing!, existing!.Status == PaymentIntentStatus.PENDING ? payUrl : null);
        // CREATED is durable. A timeout/crash retries this same order, never a second chargeable reservation.
        var created = await payOs.CreateAsync(BrowserDestination(destination, intent.PaymentIntentId, request, initial), order, ct);
        if (created.Accepted && !await destinations.PaysApprovedAccountAsync(intent, created.Bank, ct))
        {
            redirected = true;
            created = created with { Accepted = false, CheckoutUrl = null };
        }
        var view = await store.InRequestAsync(intent.ClientRequestId, async () =>
        {
            await store.LockInvoiceAsync(invoiceId, ct);
            var invoice = await settlement.InvoiceAsync(invoiceId, ct);
            var current = await store.ByRequestAsync(intent.ClientRequestId, ct) ?? throw new BillingException(404, "PAYMENT_INTENT_NOT_FOUND");
            BillingActor.Require(reservation!.Matches(current), 409, "PAYMENT_REQUEST_CONFLICT");
            if (current.Status != PaymentIntentStatus.CREATED)
            {
                payUrl = current.CheckoutUrl;
                return PaymentRules.View(current);
            }
            BillingActor.Require(PaymentRules.Collectible(invoice.Status) && invoice.PaidAmount == 0 && !(current.ProviderAmountPaid > 0), 409, "INVOICE_NOT_PAYABLE");
            BillingActor.Require(invoice.DueAt is null || invoice.DueAt > Now, 409, "PAYMENT_DEADLINE_EXPIRED");
            payUrl = created.CheckoutUrl;
            current.CheckoutUrl = created.Accepted ? created.CheckoutUrl : null;
            if (created.Details is not null)
                CaptureDetails(current, created.Details);
            current.ProviderSyncedAt = created.Accepted ? Now : null;
            var next = created.Accepted ? PaymentIntentStatus.PENDING : PaymentIntentStatus.FAILED;
            if (current.Status == PaymentIntentStatus.CREATED)
            {
                current.Status = next;
                current.UpdatedAt = Now;
                await store.SaveAsync(ct);
            }
            return PaymentRules.View(current);
        }, ct);
        // Closed here while PayOS was still creating the order: close it there too.
        var orphaned = created.Accepted && view.Status is PaymentIntentStatus.CANCELLED or PaymentIntentStatus.EXPIRED;
        if (redirected || orphaned)
        {
            try
            {
                await payOs.CancelAsync(destination, OrderCode(intent), ct);
            }
            catch (BillingException)
            {
                // The link was never shown to anyone; it expires with the invoice deadline.
            }
            if (redirected)
                throw new BillingException(409, "PAYOUT_BANK_ACCOUNT_CHANGED");
        }
        return new(view, view.Status == PaymentIntentStatus.PENDING ? payUrl : null);
    }

    private PayOsDestination BrowserDestination(PayOsDestination destination, Guid intent, CreatePaymentIntent request, bool initial)
    {
        destination = payOsRuntime.ForBrowser(destination, request.ReturnOrigin);
        Uri Callback(Uri uri, Guid id, bool cancelled)
        {
            var builder = new UriBuilder(uri);
            if (request.ReturnToMobile)
                builder.Path = cancelled ? "/payment/mobile/cancel" : "/payment/mobile/return";
            builder.Query = (uri.Query.Length > 1 ? uri.Query[1..] + "&" : "") + "paymentIntentId=" + id.ToString("D");
            if (initial && request.RegistrationId is { } registration)
                builder.Query = builder.Query[1..] + "&registrationId=" + registration.ToString("D");
            if (request.ReturnPath is { } path)
                builder.Query = builder.Query[1..] + "&returnPath=" + Uri.EscapeDataString(path);
            return builder.Uri;
        }
        return destination with
        {
            ReturnUrl = Callback(destination.ReturnUrl, intent, false),
            CancelUrl = Callback(destination.CancelUrl, intent, true)
        };
    }
}
