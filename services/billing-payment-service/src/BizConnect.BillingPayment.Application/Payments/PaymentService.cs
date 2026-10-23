using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using BizConnect.BillingPayment.Application.Configuration;
using BizConnect.BillingPayment.Application.Invoices;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.Domain.Policies;

namespace BizConnect.BillingPayment.Application.Payments;

/// <summary>
/// Payment intents over PayOS. New payments use the platform channel for subscriptions and the tenant's default
/// merchant for membership/event fees; refresh and webhooks always use the merchant snapshot of the intent.
/// </summary>
public sealed class PaymentService(IPaymentStore store, IBillingActor actor, IPayOsRuntime payOsRuntime, IPayOsClient payOs,
    TimeProvider clock, IMerchantCredentialSource? merchants = null, IPaymentActivityGuard? activity = null)
{
    private const long MaxSafeOrderCode = 9007199254740991; // PayOS order codes must stay JavaScript-safe integers.
    private DateTimeOffset Now => InvoiceRules.Utc(clock.GetUtcNow());
    private static PayOsOrder PayOsOrderOf(PaymentIntent intent, Invoice invoice) => new(OrderCode(intent),
        checked((long)intent.RequestedAmount), "BC" + intent.PaymentIntentId.ToString("N")[..7].ToUpperInvariant(), intent.ExpiresAt, invoice.InvoiceNumber);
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
        return destination with { ReturnUrl = Callback(destination.ReturnUrl, intent), CancelUrl = Callback(destination.CancelUrl, intent) };
    }
    private static long RandomOrderCode()
    {
        var code = BitConverter.ToInt64(RandomNumberGenerator.GetBytes(8)) & MaxSafeOrderCode;
        return code == 0 ? 1 : code;
    }
    private static long OrderCode(PaymentIntent intent) =>
        long.TryParse(intent.ProviderReference, NumberStyles.None, CultureInfo.InvariantCulture, out var code) && code is > 0 and <= MaxSafeOrderCode
            ? code : throw new BillingException(409, "PAYOS_RESULT_MISMATCH");
    private async Task<Invoice> Invoice(Guid id, CancellationToken ct) =>
        await store.InvoiceAsync(id, ct) ?? throw new BillingException(404, "INVOICE_NOT_FOUND");
    private async Task<PaymentProvider> ProviderOf(PaymentIntent intent, CancellationToken ct) =>
        (await store.ChannelByIdAsync(intent.PaymentChannelId, ct))?.ProviderCode ?? throw new BillingException(422, "PAYMENT_CHANNEL_UNAVAILABLE");

    /// <summary>The tenant configuration snapshot of an intent; null for platform-subscription payments.</summary>
    private async Task<TenantPaymentConfiguration?> SnapshotConfiguration(PaymentIntent intent, CancellationToken ct)
    {
        if (intent.TenantPaymentConfigurationId is null) return null;
        var config = await store.ConfigurationAsync(intent.TenantPaymentConfigurationId.Value, ct);
        BillingActor.Require(config is not null && config.DestinationReference == intent.DestinationReferenceSnapshot &&
            !string.IsNullOrWhiteSpace(config.SecretReference), 422, "PAYMENT_DESTINATION_UNAVAILABLE");
        if (config!.SecretReference!.StartsWith(MerchantReferences.Prefix, StringComparison.Ordinal))
        {
            var id = MerchantReferences.Parse(config.SecretReference) ?? throw new BillingException(422, "MERCHANT_CREDENTIAL_NOT_AVAILABLE");
            var c = merchants is null ? null : await merchants.FindAsync(id, ct);
            BillingActor.Require(c is not null && c.ScopeId == config.TenantId, 422, "PAYMENT_DESTINATION_UNAVAILABLE");
            MerchantReferences.Bind(c!, await ProviderOf(intent, ct), intent.DestinationReferenceSnapshot!, config.TenantPaymentConfigurationId);
        }
        return config;
    }
    private async Task<PayOsDestination> PayOsDestination(PaymentIntent intent, CancellationToken ct)
    {
        if (intent.MerchantCredentialId is not null)
            return await payOsRuntime.DestinationAsync(intent.DestinationReferenceSnapshot!, await StoredReference(intent, PaymentProvider.PAYOS, ct), ct);
        var config = await SnapshotConfiguration(intent, ct);
        if (config is null)
        {
            var platform = await payOsRuntime.LegacyPlatformAsync(ct);
            BillingActor.Require(platform.ClientId == intent.DestinationReferenceSnapshot, 422, "PAYMENT_DESTINATION_CHANGED");
            return platform;
        }
        return await payOsRuntime.DestinationAsync(intent.DestinationReferenceSnapshot!, config.SecretReference!, ct);
    }
    private async Task<string> StoredReference(PaymentIntent intent, PaymentProvider provider, CancellationToken ct)
    {
        var c = merchants is null ? null : await merchants.FindAsync(intent.MerchantCredentialId!.Value, ct);
        BillingActor.Require(c is not null, 422, "MERCHANT_CREDENTIAL_NOT_AVAILABLE");
        MerchantReferences.Bind(c!, provider, intent.DestinationReferenceSnapshot!, intent.TenantPaymentConfigurationId);
        return MerchantReferences.Of(c!.MerchantCredentialId);
    }

    public Task<PaymentLaunch> CreateAsync(Guid invoiceId, CreatePaymentIntent request, CancellationToken ct) =>
        CreateCoreAsync(invoiceId, request, null, null, ct);
    public async Task<InvoiceCheckoutSummary> CheckoutSummaryAsync(Guid invoiceId, CancellationToken ct)
    {
        var invoice = await Invoice(invoiceId, ct);
        PaymentRules.Access(actor.Identity, invoice, false);
        return new(invoice.InvoiceId, invoice.Status, invoice.TotalAmount, invoice.PaidAmount,
            invoice.Status == InvoiceStatus.VOID ? 0 : Math.Max(0, invoice.TotalAmount - invoice.PaidAmount),
            invoice.DueAt, invoice.DiscountAmount, invoice.DiscountDescription, invoice.InvoiceNumber, invoice.IssuedAt);
    }
    public Task<PaymentLaunch> CreatePlatformAsync(Guid tenant, Guid subscription, Guid invoiceId, CreatePaymentIntent request,
        BillingServiceActor caller, CancellationToken ct)
    {
        caller.PlatformCaller(tenant, "billing.platform-subscription.pay");
        BillingActor.Require(subscription != Guid.Empty, 400, "INVALID_SOURCE_ID");
        return CreateCoreAsync(invoiceId, request, tenant, subscription, ct);
    }
    private async Task<PaymentLaunch> CreateCoreAsync(Guid invoiceId, CreatePaymentIntent request, Guid? platformTenant, Guid? platformSource, CancellationToken ct)
    {
        BillingActor.Require(invoiceId != Guid.Empty && request.ClientRequestId != Guid.Empty, 400, "INVALID_PAYMENT_REQUEST");
        PaymentRules.ReturnPath(request.ReturnPath);
        var prepared = await store.InRequestAsync(request.ClientRequestId, async () =>
        {
            await store.LockInvoiceAsync(invoiceId, ct);
            var invoice = await Invoice(invoiceId, ct);
            if (platformTenant is null) PaymentRules.Access(actor.Identity, invoice, true);
            else BillingActor.Require(invoice.SourceType == InvoiceSourceType.PLATFORM_SUBSCRIPTION && invoice.SourceId == platformSource
                && invoice.TenantId == platformTenant && invoice.PayerType == PayerType.TENANT && invoice.PayerId == platformTenant
                && invoice.PayeeType == PayeeType.PLATFORM && invoice.PayeeId == null, 403, "PLATFORM_PAYMENT_SOURCE_MISMATCH");
            var existing = await store.ByRequestAsync(request.ClientRequestId, ct);
            if (existing is not null)
            {
                BillingActor.Require(existing.InvoiceId == invoiceId, 409, "PAYMENT_REQUEST_CONFLICT");
                return (Intent: existing, Destination: (PayOsDestination?)null, New: false);
            }
            BillingActor.Require(invoice.SourceType != InvoiceSourceType.EVENT_FEE || invoice.DueAt is null || invoice.DueAt > Now,
                409, "EVENT_PAYMENT_HOLD_EXPIRED");
            BillingActor.Require(invoice.DueAt is null || invoice.DueAt > Now, 409, "PAYMENT_DEADLINE_EXPIRED");
            // Owner-service reads are authoritative; an earlier intent still settles or replays normally.
            if (activity is null) throw new BillingException(503, "PAYMENT_ACTIVITY_UNAVAILABLE");
            await activity.EnsureAsync(invoice, ct);
            var amount = PaymentRules.Payable(invoice);
            var attempts = await store.InvoiceIntentsAsync(invoiceId, ct);
            BillingActor.Require(!attempts.Any(i => i.Status != PaymentIntentStatus.SUCCEEDED && i.ProviderAmountPaid > 0),
                409, "PAYMENT_REQUIRES_RECONCILIATION");
            var open = attempts.Where(i => i.Status is PaymentIntentStatus.CREATED or PaymentIntentStatus.PENDING).ToArray();
            BillingActor.Require(open.Length <= 1, 409, "PAYMENT_REQUIRES_RECONCILIATION");
            if (open.Length == 1) return (Intent: open[0], Destination: (PayOsDestination?)null, New: false);
            PaymentChannel? channel;
            TenantPaymentConfiguration? config = null;
            if (invoice.SourceType == InvoiceSourceType.PLATFORM_SUBSCRIPTION)
            {
                channel = await store.ChannelAsync(ct);
                BillingActor.Require(channel is not null && channel.Status == ActiveStatus.ACTIVE, 422, "PAYOS_CHANNEL_NOT_ACTIVE");
            }
            else
            {
                BillingActor.Require(invoice.PayeeType == PayeeType.TENANT && invoice.PayeeId == invoice.TenantId, 422, "INVALID_PAYMENT_PAYEE");
                config = await store.DefaultForTenantAsync(invoice.PayeeId!.Value, ct);
                BillingActor.Require(config is not null && config.Status == ActiveStatus.ACTIVE && config.IsDefault &&
                    config.DestinationType == DestinationType.MERCHANT_ACCOUNT && !string.IsNullOrWhiteSpace(config.SecretReference),
                    422, "TENANT_PAYMENT_CONFIGURATION_NOT_AVAILABLE");
                channel = await store.ChannelByIdAsync(config!.PaymentChannelId, ct);
                BillingActor.Require(channel is not null && ConfigurationRules.SupportedChannel(channel),422,"TENANT_PAYMENT_CHANNEL_UNSUPPORTED");
            }
            var provider = channel!.ProviderCode;
            BillingActor.Require(provider == PaymentProvider.PAYOS, 422, "PAYMENT_CHANNEL_UNAVAILABLE");
            var destination = config is null ? await payOsRuntime.PlatformAsync(ct)
                : await payOsRuntime.DestinationAsync(config.DestinationReference, config.SecretReference!, ct);
            // Reject an untrusted browser origin before persisting a provider-order reservation.
            destination = payOsRuntime.ForBrowser(destination, request.ReturnOrigin);
            var intent = new PaymentIntent { PaymentIntentId = Guid.NewGuid(), InvoiceId = invoiceId,
                PaymentChannelId = channel!.PaymentChannelId, TenantPaymentConfigurationId = config?.TenantPaymentConfigurationId,
                DestinationReferenceSnapshot = destination.ClientId, ClientRequestId = request.ClientRequestId,
                RequestedAmount = amount, Status = PaymentIntentStatus.CREATED, CreatedAt = Now, UpdatedAt = Now,
                ExpiresAt = invoice.DueAt is { } deadline ? DateTimeOffset.FromUnixTimeSeconds(deadline.ToUnixTimeSeconds()) : null };
            var reference = destination.SecretReference;
            if (reference.StartsWith(MerchantReferences.Prefix, StringComparison.Ordinal))
            {
                var credentialId = MerchantReferences.Parse(reference) ?? throw new BillingException(422, "MERCHANT_CREDENTIAL_NOT_AVAILABLE");
                var credential = merchants is null ? null : await merchants.FindAsync(credentialId, ct);
                BillingActor.Require(credential is not null, 422, "MERCHANT_CREDENTIAL_NOT_AVAILABLE");
                MerchantReferences.Bind(credential!, provider, intent.DestinationReferenceSnapshot!, config?.TenantPaymentConfigurationId);
                BillingActor.Require(config is null || credential!.ScopeId == invoice.PayeeId, 422, "PAYMENT_DESTINATION_UNAVAILABLE");
                intent.MerchantCredentialId = credentialId;
            }
            else if(config is not null && merchants is not null)
                await merchants.AuthorizeLegacyTenantAsync(reference, provider, invoice.PayeeId!.Value, ct);
            // A random JavaScript-safe order code (unique index on provider_reference).
            intent.ProviderReference = RandomOrderCode().ToString(CultureInfo.InvariantCulture);
            store.AddIntent(intent); await store.SaveAsync(ct);
            return (Intent: intent, Destination: (PayOsDestination?)destination, New: true);
        }, ct);
        if (!prepared.New)
        {
            var intent = prepared.Intent;
            if (intent.Status is not (PaymentIntentStatus.CREATED or PaymentIntentStatus.PENDING))
                return new(PaymentRules.View(intent));
            var invoice = await Invoice(invoiceId, ct);
            if (!PaymentRules.Collectible(invoice.Status))
                return new(PaymentRules.View(intent));
            // A stored link may have been cancelled on the PayOS page or expired there: always ask PayOS first, so
            // a dead link is never handed out again. A finished attempt is returned as such and the client starts anew.
            if (invoice.DueAt <= Now)
                return new(await RefreshCoreAsync(intent, ct));
            var destination = await PayOsDestination(intent, ct);
            PayOsPaymentState state;
            try { state = await payOs.QueryAsync(destination, OrderCode(intent), ct); }
            catch (BillingException missing) when (missing.Code == "PAYOS_ORDER_NOT_FOUND"
                && intent.Status == PaymentIntentStatus.CREATED && string.IsNullOrWhiteSpace(intent.CheckoutUrl)
                && intent.ProviderSyncedAt is null && intent.ProviderAmountPaid is null or 0)
            {
                // The reservation survived an interrupted/failed create, but PayOS has no such order.
                // Retry the same order under the invoice lock; never allocate a second payable order.
                return await LaunchCreatedAsync(invoiceId, intent, destination, request, platformSource is not null, ct);
            }
            catch (BillingException unreachable) when (!string.IsNullOrWhiteSpace(intent.CheckoutUrl) && (unreachable.Status == 503
                || unreachable.Code is "PAYOS_UNAVAILABLE" or "PAYOS_TIMEOUT" or "PAYOS_HTTP_ERROR"))
            {
                // PayOS cannot answer: nothing proves the link dead, and nobody can pay elsewhere meanwhile.
                return new(PaymentRules.View(intent), intent.CheckoutUrl);
            }
            var recovered = await Settle(intent.ClientRequestId, VerifiedPayment.FromPayOs(destination.ClientId, state), false, ct);
            if (recovered.Status is not (PaymentIntentStatus.CREATED or PaymentIntentStatus.PENDING)) return new(recovered);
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

    private async Task<PaymentLaunch> LaunchCreatedAsync(Guid invoiceId, PaymentIntent intent, PayOsDestination destination,
        CreatePaymentIntent request, bool initial, CancellationToken ct)
    {
        string? payUrl = null;
        var view = await store.InRequestAsync(intent.ClientRequestId, async () =>
        {
            await store.LockInvoiceAsync(invoiceId, ct);
            var invoice = await Invoice(invoiceId, ct);
            BillingActor.Require(PaymentRules.Collectible(invoice.Status), 409, "INVOICE_NOT_PAYABLE");
            BillingActor.Require(invoice.SourceType != InvoiceSourceType.EVENT_FEE || invoice.DueAt is null || invoice.DueAt > Now,
                409, "EVENT_PAYMENT_HOLD_EXPIRED");
            var current = (await store.ByRequestAsync(intent.ClientRequestId, ct))!;
            if (current.Status != PaymentIntentStatus.CREATED)
            {
                payUrl = current.CheckoutUrl;
                return PaymentRules.View(current);
            }
            BillingActor.Require(invoice.DueAt is null || invoice.DueAt > Now, 409, "PAYMENT_DEADLINE_EXPIRED");
            if (activity is null) throw new BillingException(503, "PAYMENT_ACTIVITY_UNAVAILABLE");
            await activity.EnsureAsync(invoice, ct);
            // The invoice lock serializes checkout creation against cancellation; an ambiguous I/O failure leaves CREATED persisted.
            var created = await payOs.CreateAsync(BrowserDestination(destination, current.PaymentIntentId, request, initial), PayOsOrderOf(current, invoice), ct);
            payUrl = created.CheckoutUrl;
            current.CheckoutUrl = created.Accepted ? created.CheckoutUrl : null;
            if (created.Details is not null) CaptureDetails(current, created.Details);
            current.ProviderSyncedAt = created.Accepted ? Now : null;
            var next = created.Accepted ? PaymentIntentStatus.PENDING : PaymentIntentStatus.FAILED;
            if (current.Status == PaymentIntentStatus.CREATED)
            {
                current.Status = next; current.UpdatedAt = Now; await store.SaveAsync(ct);
            }
            return PaymentRules.View(current);
        }, ct);
        return new(view, view.Status == PaymentIntentStatus.PENDING ? payUrl : null);
    }
    public async Task ReconcileEventFeeAsync(Guid tenant, Guid registration, BillingServiceActor caller, CancellationToken ct)
    {
        caller.EventFeeCaller(tenant, "billing.event-fee.read");
        var invoices = await store.EventFeeInvoicesAsync(tenant, [registration], ct);
        foreach (var invoice in invoices)
        {
            var intents = await store.InvoiceIntentsAsync(invoice.InvoiceId, ct);
            foreach (var intent in intents.Where(i => i.Status is PaymentIntentStatus.CREATED or PaymentIntentStatus.PENDING).ToArray())
            {
                var destination = await PayOsDestination(intent, ct);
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
                    var destination = await PayOsDestination(intent, ct);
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
            var destination = await PayOsDestination(intent, ct);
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

    public async Task<PaymentStatusView> GetAsync(Guid id, CancellationToken ct)
    {
        var known = await store.IntentAsync(id, ct) ?? throw new BillingException(404, "PAYMENT_INTENT_NOT_FOUND");
        return await store.InRequestAsync(known.ClientRequestId, async () =>
        {
            await store.LockInvoiceAsync(known.InvoiceId, ct);
            var intent = (await store.ByRequestAsync(known.ClientRequestId, ct))!;
            var invoice = await Invoice(intent.InvoiceId, ct);
            PaymentRules.Access(actor.Identity, invoice, false);
            // Payer-scoped financial projection, not access to generic invoice administration.
            // Shared transaction locks read a consistent committed intent/invoice settlement snapshot.
            return new PaymentStatusView(PaymentRules.View(intent), new InvoicePaymentView(invoice.InvoiceId,
                invoice.Status, invoice.TotalAmount, invoice.PaidAmount,
                invoice.Status == InvoiceStatus.VOID ? 0 : invoice.TotalAmount - invoice.PaidAmount, invoice.PaidAt, invoice.Version,
                invoice.SourceType, invoice.SourceId, invoice.TenantId, invoice.InvoiceNumber, invoice.IssuedAt, invoice.DueAt));
        }, ct);
    }
    public async Task<PaymentIntentView> RefreshAsync(Guid id, CancellationToken ct)
    {
        var intent = await store.IntentAsync(id, ct) ?? throw new BillingException(404, "PAYMENT_INTENT_NOT_FOUND");
        PaymentRules.Access(actor.Identity, await Invoice(intent.InvoiceId, ct), false);
        return await RefreshCoreAsync(intent, ct);
    }
    public async Task<PaymentIntentView> RefreshPlatformAsync(Guid tenant, Guid subscription, Guid invoiceId, Guid id,
        BillingServiceActor caller, CancellationToken ct)
    {
        caller.PlatformCaller(tenant, "billing.platform-subscription.pay");
        var intent = await store.IntentAsync(id, ct) ?? throw new BillingException(404, "PAYMENT_INTENT_NOT_FOUND");
        var invoice = await Invoice(invoiceId, ct);
        BillingActor.Require(intent.InvoiceId == invoiceId && invoice.SourceType == InvoiceSourceType.PLATFORM_SUBSCRIPTION &&
            invoice.SourceId == subscription && invoice.TenantId == tenant && invoice.PayerType == PayerType.TENANT &&
            invoice.PayerId == tenant && invoice.PayeeType == PayeeType.PLATFORM && invoice.PayeeId is null,
            403, "PLATFORM_PAYMENT_SOURCE_MISMATCH");
        return await RefreshCoreAsync(intent, ct);
    }
    // Trusted background synchronization only; never exposed as an unauthenticated HTTP endpoint.
    public async Task SynchronizeKnownAsync(Guid id, CancellationToken ct)
    {
        var intent = await store.IntentAsync(id, ct) ?? throw new BillingException(404, "PAYMENT_INTENT_NOT_FOUND");
        try { await RefreshCoreAsync(intent, ct); }
        catch
        {
            // Back off failed queries too, so one unavailable merchant cannot starve other invoices.
            if (!ct.IsCancellationRequested) await store.InRequestAsync(intent.ClientRequestId, async () => {
                await store.LockInvoiceAsync(intent.InvoiceId, ct);
                var current = await store.ByRequestAsync(intent.ClientRequestId, ct);
                if (current is not null) { current.UpdatedAt = Now; await store.SaveAsync(ct); }
                return true;
            }, ct);
            throw;
        }
    }
    private async Task<PaymentIntentView> RefreshCoreAsync(PaymentIntent intent, CancellationToken ct)
    {
        BillingActor.Require(await ProviderOf(intent, ct) == PaymentProvider.PAYOS, 422, "PAYMENT_CHANNEL_UNAVAILABLE");
        var destination = await PayOsDestination(intent, ct);
        var state = await payOs.QueryAsync(destination, OrderCode(intent), ct);
        var invoice = await Invoice(intent.InvoiceId, ct);
        if (invoice.DueAt <= Now && invoice.PaidAmount == 0 && state.AmountPaid == 0 && state.Status is "PENDING" or "PROCESSING")
        {
            ValidateCancellation(intent, state, "SUBSCRIPTION");
            state = await payOs.CancelAsync(destination, OrderCode(intent), ct);
        }
        return await Settle(intent.ClientRequestId, VerifiedPayment.FromPayOs(destination.ClientId, state), false, ct);
    }
    /// <summary>
    /// PayOS webhook. The signed notification only triggers settlement: the authoritative state is re-read from
    /// the PayOS API with the merchant's credentials. Unknown order codes (including PayOS's webhook URL check)
    /// are acknowledged without any state change.
    /// </summary>
    public async Task PayOsWebhookAsync(JsonElement data, string signature, CancellationToken ct)
    {
        long orderCode = 0;
        BillingActor.Require(data.ValueKind == JsonValueKind.Object && signature is { Length: 64 } &&
            data.TryGetProperty("orderCode", out var code) && code.ValueKind == JsonValueKind.Number &&
            code.TryGetInt64(out orderCode) && orderCode > 0, 400, "INVALID_PAYOS_WEBHOOK");
        var intent = await store.ByOrderAsync(orderCode.ToString(CultureInfo.InvariantCulture), ct);
        if (intent is null || await ProviderOf(intent, ct) != PaymentProvider.PAYOS) return;
        var destination = await PayOsDestination(intent, ct);
        if (!await payOs.VerifyWebhookAsync(destination, data, signature, ct)) throw new BillingException(401, "PAYOS_WEBHOOK_SIGNATURE_INVALID");
        var state = await payOs.QueryAsync(destination, orderCode, ct);
        await Settle(intent.ClientRequestId, VerifiedPayment.FromPayOs(destination.ClientId, state), true, ct);
    }
    private async Task<PaymentIntentView> Settle(Guid requestId, VerifiedPayment result, bool notification, CancellationToken ct) =>
        await store.InRequestAsync(requestId, async () =>
        {
            var intent = await store.ByRequestAsync(requestId, ct) ?? throw new BillingException(404, "PAYMENT_INTENT_NOT_FOUND");
            await store.LockInvoiceAsync(intent.InvoiceId, ct);
            var invoice = await Invoice(intent.InvoiceId, ct);
            BillingActor.Require(result.Merchant == intent.DestinationReferenceSnapshot && result.OrderId == intent.ProviderReference &&
                result.RequestVerified && result.Amount == intent.RequestedAmount, 409, result.Provider + "_RESULT_MISMATCH");
            if (notification && await store.WebhookAsync(result.Provider, result.EventId, ct) is not null) return PaymentRules.View(intent);
            intent.ProviderStatus = result.ProviderStatus;
            intent.ProviderSyncedAt = Now;
            if (result.Details is not null) CaptureDetails(intent, result.Details);
            // A later response cannot erase already observed funds and make a purchase safe to void.
            intent.ProviderAmountPaid = result.ProviderAmountPaid is { } received
                ? Math.Max(intent.ProviderAmountPaid ?? 0, received) : intent.ProviderAmountPaid;
            intent.UpdatedAt = Now;
            if (result.Outcome == PaymentOutcome.Succeeded)
            {
                // A late bank transfer cannot resurrect a closed purchase or over-allocate an invoice.
                // Retain the verified provider facts for reconciliation instead of rolling them back.
                if (intent.Status == PaymentIntentStatus.SUCCEEDED ||
                    intent.Status is PaymentIntentStatus.CREATED or PaymentIntentStatus.PENDING && PaymentRules.Collectible(invoice.Status)
                    && invoice.PaidAmount == 0 && intent.RequestedAmount == invoice.TotalAmount)
                    await AcceptPayment(intent, invoice, result, ct);
            }
            else if (result.Outcome == PaymentOutcome.Failed && intent.Status is PaymentIntentStatus.CREATED or PaymentIntentStatus.PENDING or PaymentIntentStatus.FAILED)
            { intent.Status = result.ProviderStatus switch { "CANCELLED" => PaymentIntentStatus.CANCELLED,
                "EXPIRED" => PaymentIntentStatus.EXPIRED, _ => PaymentIntentStatus.FAILED }; intent.UpdatedAt = Now; }
            if (result.Outcome == PaymentOutcome.Pending && intent.Status == PaymentIntentStatus.CREATED)
            { intent.Status = PaymentIntentStatus.PENDING; intent.UpdatedAt = Now; }
            if (result.ProviderStatus is "CANCELLED" or "EXPIRED" && intent.ProviderAmountPaid == 0
                && intent.Status is PaymentIntentStatus.CANCELLED or PaymentIntentStatus.EXPIRED)
                await SynchronizeUnpaidCancellationAsync(invoice, intent, ct);
            if (notification)
            {
                // Deliberately whitelist metadata, never retain signature, credentials, extraData or raw provider response.
                store.AddWebhook(new PaymentWebhookEvent { PaymentWebhookEventId = Guid.NewGuid(), ProviderCode = result.Provider,
                    ProviderEventId = result.EventId, EventType = result.Provider.ToString().ToLowerInvariant() + ".payment.result",
                    SignatureValid = true, ReceivedAt = Now, ProcessedAt = Now, Status = WebhookStatus.PROCESSED,
                    Payload = JsonSerializer.Serialize(new { result.OrderId, result.TransactionId, Outcome = result.Outcome.ToString(), result.Amount }) });
            }
            await store.SaveAsync(ct); return PaymentRules.View(intent);
        }, ct);
    // Runs under the settlement invoice lock. A provider cancellation ends its unpaid purchase,
    // but must never close a newer checkout or discard money received on another attempt.
    private async Task SynchronizeUnpaidCancellationAsync(Invoice invoice, PaymentIntent cancelled, CancellationToken ct)
    {
        if (invoice.SourceType is not (InvoiceSourceType.MEMBERSHIP_FEE or InvoiceSourceType.PLATFORM_SUBSCRIPTION or InvoiceSourceType.EVENT_FEE) || invoice.Status != InvoiceStatus.ISSUED
            || invoice.PaidAmount != 0) return;
        var others = (await store.InvoiceIntentsAsync(invoice.InvoiceId, ct))
            .Where(i => i.PaymentIntentId != cancelled.PaymentIntentId).ToArray();
        if (others.Any(i => i.Status is PaymentIntentStatus.CREATED or PaymentIntentStatus.PENDING or PaymentIntentStatus.SUCCEEDED
            || i.ProviderAmountPaid > 0)) return;
        foreach (var other in others)
        {
            var destination = await PayOsDestination(other, ct);
            var state = await payOs.QueryAsync(destination, OrderCode(other), ct);
            BillingActor.Require(state.OrderCode == OrderCode(other) && state.Amount == other.RequestedAmount,
                409, "PAYOS_RESULT_MISMATCH");
            if (state.AmountPaid != 0 || state.Status is not ("CANCELLED" or "EXPIRED")) return;
            other.Status = state.Status == "EXPIRED" ? PaymentIntentStatus.EXPIRED : PaymentIntentStatus.CANCELLED;
            other.ProviderStatus = state.Status; other.ProviderAmountPaid = state.AmountPaid; other.UpdatedAt = Now;
            other.ProviderSyncedAt = Now; if (state.Details is not null) CaptureDetails(other, state.Details);
        }
        var history = InvoiceRules.Transition(invoice, InvoiceStatus.VOID, invoice.Version, Now, ActorType.SYSTEM, null,
            "PayOS confirmed closure of unpaid checkout");
        store.AddTransition(history, InvoiceEvents.Changed(invoice, history));
    }
    private static void CaptureDetails(PaymentIntent intent, PayOsPaymentDetails details)
    {
        var old = PayOsPaymentDetails.Read(intent.ProviderDetails);
        BillingActor.Require(old?.PaymentLinkId is null || details.PaymentLinkId is null || old.PaymentLinkId == details.PaymentLinkId,
            409, "PAYOS_RESULT_MISMATCH");
        intent.ProviderDetails = (details with {
            PaymentLinkId = details.PaymentLinkId ?? old?.PaymentLinkId,
            Description = details.Description ?? old?.Description,
            CreatedAt = details.CreatedAt ?? old?.CreatedAt,
            CancelledAt = details.CancelledAt ?? old?.CancelledAt,
            CancellationReason = details.CancellationReason ?? old?.CancellationReason
        }).Serialize();
    }
    private async Task AcceptPayment(PaymentIntent intent, Invoice invoice, VerifiedPayment result, CancellationToken ct)
    {
        var mismatch = result.Provider + "_RESULT_MISMATCH";
        BillingActor.Require(!string.IsNullOrWhiteSpace(result.TransactionId) && result.TransactionId.Length <= 150, 409, mismatch);
        var transactionId = result.TransactionId!;
        await store.LockProviderTransactionAsync(transactionId, ct);
        var previous = await store.TransactionAsync(transactionId, ct);
        if (previous is not null)
        {
            BillingActor.Require(previous.PaymentIntentId == intent.PaymentIntentId && previous.Amount == intent.RequestedAmount &&
                previous.Status == PaymentTransactionStatus.SUCCEEDED &&
                intent.Status == PaymentIntentStatus.SUCCEEDED, 409, result.Provider + "_TRANSACTION_REPLAY_CONFLICT");
            if (result.OccurredAt is { } providerTime)
            {
                var occurredAt = InvoiceRules.Utc(providerTime);
                BillingActor.Require(occurredAt >= intent.CreatedAt.AddMinutes(-5) && occurredAt <= Now.AddMinutes(5), 409, "PAYOS_RESULT_TIME_INVALID");
                var changedTime = previous.OccurredAt != occurredAt;
                previous.OccurredAt = occurredAt;
                if (changedTime) await store.SaveAsync(ct);
                if (invoice.Status == InvoiceStatus.PAID && intent.RequestedAmount == invoice.TotalAmount && invoice.PaidAt != occurredAt)
                {
                    invoice.PaidAt = occurredAt; invoice.UpdatedAt = Now;
                    var corrected = new InvoiceStatusHistory { InvoiceStatusHistoryId = Guid.NewGuid(), InvoiceId = invoice.InvoiceId,
                        FromStatus = invoice.Status, ToStatus = invoice.Status, ChangedByType = ActorType.SYSTEM,
                        ChangedAt = Now, Reason = "Payment time reconciled with verified PayOS bank transaction" };
                    store.AddTransition(corrected, InvoiceEvents.Changed(invoice, corrected));
                }
            }
            if (invoice.Status == InvoiceStatus.PAID) await EnsureReceiptAsync(invoice, intent, previous, ct);
            return;
        }
        BillingActor.Require(intent.Status is PaymentIntentStatus.CREATED or PaymentIntentStatus.PENDING, 409, "PAYMENT_INTENT_TERMINAL_CONFLICT");
        BillingActor.Require(PaymentRules.Collectible(invoice.Status) && invoice.PaidAmount == 0 && intent.RequestedAmount == invoice.TotalAmount,
            409, "PAYMENT_OVERPAYMENT_OR_INVOICE_CLOSED");
        var allocated = await store.AllocatedAsync(invoice.InvoiceId, ct);
        BillingActor.Require(allocated == invoice.PaidAmount, 409, "INVOICE_ALLOCATION_INVARIANT_VIOLATION");
        // Preserve the provider transaction time separately from the time of verification.
        var occurred = result.OccurredAt ?? throw new BillingException(503, "PAYOS_TRANSACTION_TIME_UNAVAILABLE");
        BillingActor.Require(occurred >= intent.CreatedAt.AddMinutes(-5) && occurred <= Now.AddMinutes(5), 409, result.Provider + "_RESULT_TIME_INVALID");
        var transaction = new PaymentTransaction { PaymentTransactionId = Guid.NewGuid(), PaymentIntentId = intent.PaymentIntentId,
            PaymentChannelId = intent.PaymentChannelId, ProviderTransactionId = transactionId, TransactionType = TransactionType.PAYMENT,
            Amount = intent.RequestedAmount, Status = PaymentTransactionStatus.SUCCEEDED,
            OccurredAt = InvoiceRules.Utc(occurred), VerifiedAt = Now, CreatedAt = Now };
        store.AddTransaction(transaction, new PaymentAllocation { PaymentAllocationId = Guid.NewGuid(),
            InvoiceId = invoice.InvoiceId, PaymentTransactionId = transaction.PaymentTransactionId,
            AllocatedAmount = transaction.Amount, AllocatedAt = Now });
        var from = invoice.Status;
        invoice.PaidAmount = allocated + transaction.Amount;
        invoice.Status = InvoiceStatus.PAID;
        invoice.PaidAt = InvoiceRules.Utc(occurred); invoice.UpdatedAt = Now;
        intent.Status = PaymentIntentStatus.SUCCEEDED; intent.UpdatedAt = Now;
        await EnsureReceiptAsync(invoice, intent, transaction, ct);
        var history = new InvoiceStatusHistory { InvoiceStatusHistoryId = Guid.NewGuid(), InvoiceId = invoice.InvoiceId,
            FromStatus = from, ToStatus = invoice.Status, ChangedByType = ActorType.PROVIDER, ChangedById = null,
            Reason = "Verified " + result.Provider + " payment", ChangedAt = Now };
        store.AddTransition(history, InvoiceEvents.Changed(invoice, history));
    }
    // Shares the settlement invoice lock and DB commit: payment and receipt are durable together.
    private async Task EnsureReceiptAsync(Invoice invoice, PaymentIntent intent, PaymentTransaction payment, CancellationToken ct)
    {
        if (await store.ReceiptByTransactionAsync(payment.PaymentTransactionId, ct) is not null) return;
        store.AddReceipt(BizConnect.BillingPayment.Application.Finance.FinancialRules.AutomaticReceipt(invoice, payment, intent.InvoiceId, Now));
    }

}
