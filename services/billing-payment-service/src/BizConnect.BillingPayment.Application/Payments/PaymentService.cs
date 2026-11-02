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
public sealed partial class PaymentService(IPaymentStore store, IBillingActor actor, IPayOsRuntime payOsRuntime, IPayOsClient payOs,
    TimeProvider clock, PaymentDestinations destinations, IPaymentActivityGuard activity)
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
            if (!ct.IsCancellationRequested) await store.InRequestAsync(intent.ClientRequestId, async () =>
            {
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
        BillingActor.Require(await destinations.ProviderAsync(intent, ct) == PaymentProvider.PAYOS, 422, "PAYMENT_CHANNEL_UNAVAILABLE");
        var destination = await destinations.ResolveAsync(intent, ct);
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
        if (intent is null || await destinations.ProviderAsync(intent, ct) != PaymentProvider.PAYOS) return;
        var destination = await destinations.ResolveAsync(intent, ct);
        if (!await payOs.VerifyWebhookAsync(destination, data, signature, ct)) throw new BillingException(401, "PAYOS_WEBHOOK_SIGNATURE_INVALID");
        var state = await payOs.QueryAsync(destination, orderCode, ct);
        await Settle(intent.ClientRequestId, VerifiedPayment.FromPayOs(destination.ClientId, state), true, ct);
    }

}
