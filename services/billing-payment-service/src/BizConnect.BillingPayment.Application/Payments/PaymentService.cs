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
    private static PayOsOrder PayOsOrderOf(PaymentIntent intent) => new(OrderCode(intent),
        checked((long)intent.RequestedAmount), "BC" + intent.PaymentIntentId.ToString("N")[..7].ToUpperInvariant());
    private static PayOsDestination BrowserDestination(PayOsDestination destination, Guid intent)
    {
        static Uri Callback(Uri uri, Guid id)
        {
            var builder = new UriBuilder(uri);
            builder.Query = (uri.Query.Length > 1 ? uri.Query[1..] + "&" : "") + "paymentIntentId=" + id.ToString("D");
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
            // Owner-service reads are authoritative; an earlier intent still settles or replays normally.
            if (activity is null) throw new BillingException(503, "PAYMENT_ACTIVITY_UNAVAILABLE");
            await activity.EnsureAsync(invoice, ct);
            var amount = PaymentRules.Payable(invoice);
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
            var intent = new PaymentIntent { PaymentIntentId = Guid.NewGuid(), InvoiceId = invoiceId,
                PaymentChannelId = channel!.PaymentChannelId, TenantPaymentConfigurationId = config?.TenantPaymentConfigurationId,
                DestinationReferenceSnapshot = destination.ClientId, ClientRequestId = request.ClientRequestId,
                RequestedAmount = amount, Status = PaymentIntentStatus.CREATED, CreatedAt = Now, UpdatedAt = Now };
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
        if (!prepared.New) return new(PaymentRules.View(prepared.Intent)); // Refresh queries existing order; retries never launch a second charge.
        string? payUrl = null;
        var view = await store.InRequestAsync(request.ClientRequestId, async () =>
        {
            await store.LockInvoiceAsync(invoiceId, ct);
            var invoice = await Invoice(invoiceId, ct);
            BillingActor.Require(PaymentRules.Collectible(invoice.Status), 409, "INVOICE_NOT_PAYABLE");
            BillingActor.Require(invoice.SourceType != InvoiceSourceType.EVENT_FEE || invoice.DueAt is null || invoice.DueAt > Now,
                409, "EVENT_PAYMENT_HOLD_EXPIRED");
            var current = (await store.ByRequestAsync(request.ClientRequestId, ct))!;
            if (current.Status != PaymentIntentStatus.CREATED) return PaymentRules.View(current);
            // The invoice lock serializes checkout creation against cancellation; an ambiguous I/O failure leaves CREATED persisted.
            var created = await payOs.CreateAsync(BrowserDestination(prepared.Destination!, current.PaymentIntentId), PayOsOrderOf(current) with { ExpiresAt = invoice.SourceType == InvoiceSourceType.EVENT_FEE ? invoice.DueAt : null }, ct);
            payUrl = created.CheckoutUrl;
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
                BillingActor.Require(invoice.PaidAmount == 0 && invoice.Status is not (InvoiceStatus.PAID or InvoiceStatus.PARTIALLY_PAID),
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
                    intent.Status = PaymentIntentStatus.FAILED; intent.UpdatedAt = Now;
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
    private static void ValidateCancellation(PaymentIntent intent, PayOsPaymentState state)
    {
        BillingActor.Require(state.OrderCode == OrderCode(intent) && state.Amount == intent.RequestedAmount, 409, "PAYOS_RESULT_MISMATCH");
        BillingActor.Require(state.AmountPaid == 0 && state.Status != "PAID", 409, "EVENT_PAYMENT_ALREADY_COLLECTED");
        BillingActor.Require(state.Status is "PENDING" or "PROCESSING" or "CANCELLED" or "EXPIRED", 409, "EVENT_PAYMENT_CANCELLATION_PENDING");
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
                invoice.TotalAmount - invoice.PaidAmount, invoice.PaidAt, invoice.Version));
        }, ct);
    }
    public async Task<PaymentIntentView> RefreshAsync(Guid id, CancellationToken ct)
    {
        var intent = await store.IntentAsync(id, ct) ?? throw new BillingException(404, "PAYMENT_INTENT_NOT_FOUND");
        PaymentRules.Access(actor.Identity, await Invoice(intent.InvoiceId, ct), true);
        if (intent.Status is PaymentIntentStatus.SUCCEEDED or PaymentIntentStatus.FAILED) return PaymentRules.View(intent);
        BillingActor.Require(await ProviderOf(intent, ct) == PaymentProvider.PAYOS, 422, "PAYMENT_CHANNEL_UNAVAILABLE");
        var destination = await PayOsDestination(intent, ct);
        var state = await payOs.QueryAsync(destination, OrderCode(intent), ct);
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
            if (result.Outcome == PaymentOutcome.Succeeded)
                await AcceptPayment(intent, invoice, result, ct);
            else if (result.Outcome == PaymentOutcome.Failed && intent.Status is PaymentIntentStatus.CREATED or PaymentIntentStatus.PENDING)
            { intent.Status = PaymentIntentStatus.FAILED; intent.UpdatedAt = Now; }
            if (result.Outcome == PaymentOutcome.Pending && intent.Status == PaymentIntentStatus.CREATED)
            { intent.Status = PaymentIntentStatus.PENDING; intent.UpdatedAt = Now; }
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
            return;
        }
        BillingActor.Require(intent.Status is PaymentIntentStatus.CREATED or PaymentIntentStatus.PENDING, 409, "PAYMENT_INTENT_TERMINAL_CONFLICT");
        BillingActor.Require(PaymentRules.Collectible(invoice.Status) && intent.RequestedAmount <= invoice.TotalAmount - invoice.PaidAmount,
            409, "PAYMENT_OVERPAYMENT_OR_INVOICE_CLOSED");
        var allocated = await store.AllocatedAsync(invoice.InvoiceId, ct);
        BillingActor.Require(allocated == invoice.PaidAmount, 409, "INVOICE_ALLOCATION_INVARIANT_VIOLATION");
        // PayOS bank transfers may omit a parsable time; the order code is unique per intent, so replay is bounded by it.
        var occurred = result.OccurredAt ?? Now;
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
        invoice.Status = invoice.PaidAmount == invoice.TotalAmount ? InvoiceStatus.PAID : InvoiceStatus.PARTIALLY_PAID;
        invoice.PaidAt = invoice.Status == InvoiceStatus.PAID ? Now : null; invoice.UpdatedAt = Now;
        intent.Status = PaymentIntentStatus.SUCCEEDED; intent.UpdatedAt = Now;
        var history = new InvoiceStatusHistory { InvoiceStatusHistoryId = Guid.NewGuid(), InvoiceId = invoice.InvoiceId,
            FromStatus = from, ToStatus = invoice.Status, ChangedByType = ActorType.PROVIDER, ChangedById = null,
            Reason = "Verified " + result.Provider + " payment", ChangedAt = Now };
        store.AddTransition(history, InvoiceEvents.Changed(invoice, history));
    }
}
