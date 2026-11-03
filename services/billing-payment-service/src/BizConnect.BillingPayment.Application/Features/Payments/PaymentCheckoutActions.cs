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
            PaymentChannel? channel;
            TenantPaymentConfiguration? config = null;
            if (invoice.SourceType == InvoiceSourceType.PLATFORM_SUBSCRIPTION)
            {
                channel = await configurations.ChannelAsync(ct);
                BillingActor.Require(channel is not null && channel.Status == ActiveStatus.ACTIVE, 422, "PAYOS_CHANNEL_NOT_ACTIVE");
            }
            else
            {
                BillingActor.Require(invoice.PayeeType == PayeeType.TENANT && invoice.PayeeId == invoice.TenantId, 422, "INVALID_PAYMENT_PAYEE");
                var defaults = await configurations.DefaultsForTenantAsync(invoice.PayeeId!.Value, ct);
                if (defaults.Count > 1)
                    throw new BillingException(409, "TENANT_PAYMENT_SELECTION_AMBIGUOUS");
                config = defaults.SingleOrDefault();
                BillingActor.Require(config is not null && config.Status == ActiveStatus.ACTIVE && config.IsDefault && config.DestinationType == DestinationType.MERCHANT_ACCOUNT && !string.IsNullOrWhiteSpace(config.SecretReference), 422, "TENANT_PAYMENT_CONFIGURATION_NOT_AVAILABLE");
                channel = await configurations.ChannelByIdAsync(config!.PaymentChannelId, ct);
                BillingActor.Require(channel is not null && ConfigurationRules.SupportedChannel(channel), 422, "TENANT_PAYMENT_CHANNEL_UNSUPPORTED");
            }
            var provider = channel!.ProviderCode;
            BillingActor.Require(provider == PaymentProvider.PAYOS, 422, "PAYMENT_CHANNEL_UNAVAILABLE");
            var destination = config is null ? await payOsRuntime.PlatformAsync(ct) : await payOsRuntime.DestinationAsync(config.DestinationReference, config.SecretReference!, ct);
            // Reject an untrusted browser origin before persisting a provider-order reservation.
            destination = payOsRuntime.ForBrowser(destination, request.ReturnOrigin);
            var intent = new PaymentIntent
            {
                PaymentIntentId = Guid.NewGuid(),
                InvoiceId = invoiceId,
                PaymentChannelId = channel!.PaymentChannelId,
                TenantPaymentConfigurationId = config?.TenantPaymentConfigurationId,
                DestinationReferenceSnapshot = destination.ClientId,
                ClientRequestId = request.ClientRequestId,
                RequestedAmount = amount,
                Status = PaymentIntentStatus.CREATED,
                CreatedAt = Now,
                UpdatedAt = Now,
                ExpiresAt = invoice.DueAt is { } deadline ? DateTimeOffset.FromUnixTimeSeconds(deadline.ToUnixTimeSeconds()) : null
            };
            await destinations.BindSnapshotAsync(intent, destination.SecretReference, config, invoice.PayeeId, provider, ct);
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
            catch (BillingException missing) when (missing.Code == "PAYOS_ORDER_NOT_FOUND" && intent.Status == PaymentIntentStatus.CREATED && string.IsNullOrWhiteSpace(intent.CheckoutUrl) && intent.ProviderSyncedAt is null && intent.ProviderAmountPaid is null or 0)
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

    /// <summary>Creates the PayOS order for a reserved (CREATED) intent under the invoice lock.</summary>
    private async Task<PaymentLaunch> LaunchCreatedAsync(Guid invoiceId, PaymentIntent intent, PayOsDestination destination, CreatePaymentIntent request, bool initial, CancellationToken ct)
    {
        string? payUrl = null;
        var view = await store.InRequestAsync(intent.ClientRequestId, async () =>
        {
            await store.LockInvoiceAsync(invoiceId, ct);
            var invoice = await settlement.InvoiceAsync(invoiceId, ct);
            BillingActor.Require(PaymentRules.Collectible(invoice.Status), 409, "INVOICE_NOT_PAYABLE");
            BillingActor.Require(invoice.SourceType != InvoiceSourceType.EVENT_FEE || invoice.DueAt is null || invoice.DueAt > Now, 409, "EVENT_PAYMENT_HOLD_EXPIRED");
            var current = (await store.ByRequestAsync(intent.ClientRequestId, ct))!;
            if (current.Status != PaymentIntentStatus.CREATED)
            {
                payUrl = current.CheckoutUrl;
                return PaymentRules.View(current);
            }
            BillingActor.Require(invoice.DueAt is null || invoice.DueAt > Now, 409, "PAYMENT_DEADLINE_EXPIRED");
            await activity.EnsureAsync(invoice, ct);
            // The invoice lock serializes checkout creation against cancellation; an ambiguous I/O failure leaves CREATED persisted.
            var created = await payOs.CreateAsync(BrowserDestination(destination, current.PaymentIntentId, request, initial), PayOsOrderOf(current, invoice), ct);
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
        return new(view, view.Status == PaymentIntentStatus.PENDING ? payUrl : null);
    }

    private PayOsDestination BrowserDestination(PayOsDestination destination, Guid intent, CreatePaymentIntent request, bool initial)
    {
        destination = payOsRuntime.ForBrowser(destination, request.ReturnOrigin);
        Uri Callback(Uri uri, Guid id)
        {
            var builder = new UriBuilder(uri);
            builder.Query = (uri.Query.Length > 1 ? uri.Query[1..] + "&" : "") + "paymentIntentId=" + id.ToString("D");
            if (initial && request.RegistrationId is { } registration)
                builder.Query = builder.Query[1..] + "&registrationId=" + registration.ToString("D");
            if (request.ReturnPath is { } path)
                builder.Query = builder.Query[1..] + "&returnPath=" + Uri.EscapeDataString(path);
            return builder.Uri;
        }
        return destination with
        {
            ReturnUrl = Callback(destination.ReturnUrl, intent),
            CancelUrl = Callback(destination.CancelUrl, intent)
        };
    }
}
