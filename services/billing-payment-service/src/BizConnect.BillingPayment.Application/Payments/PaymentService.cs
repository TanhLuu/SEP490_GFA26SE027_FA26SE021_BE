using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using BizConnect.BillingPayment.Application.Configuration;
using BizConnect.BillingPayment.Application.Invoices;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.Domain.Policies;

namespace BizConnect.BillingPayment.Application.Payments;

public sealed class PaymentService(IPaymentStore store, IBillingActor actor, IMoMoRuntime runtime, IMoMoPaymentClient momo, TimeProvider clock)
{
    private DateTimeOffset Now => InvoiceRules.Utc(clock.GetUtcNow());
    private static MoMoOrder Order(PaymentIntent intent) => new(intent.ClientRequestId.ToString("N"),
        intent.ProviderReference!, checked((long)intent.RequestedAmount), "Billing invoice " + intent.InvoiceId.ToString("N"));
    private async Task<Invoice> Invoice(Guid id, CancellationToken ct) =>
        await store.InvoiceAsync(id, ct) ?? throw new BillingException(404, "INVOICE_NOT_FOUND");
    private async Task<MoMoDestination> Destination(PaymentIntent intent, CancellationToken ct)
    {
        if (intent.TenantPaymentConfigurationId is null)
        {
            var platform = await runtime.PlatformAsync(ct);
            BillingActor.Require(platform.PartnerCode == intent.DestinationReferenceSnapshot, 422, "PAYMENT_DESTINATION_CHANGED");
            return platform;
        }
        var config = await store.ConfigurationAsync(intent.TenantPaymentConfigurationId.Value, ct);
        BillingActor.Require(config is not null && config.DestinationReference == intent.DestinationReferenceSnapshot &&
            !string.IsNullOrWhiteSpace(config.SecretReference), 422, "PAYMENT_DESTINATION_UNAVAILABLE");
        return await runtime.DestinationAsync(intent.DestinationReferenceSnapshot!, config!.SecretReference!, ct);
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
                return (Intent: existing, Destination: (MoMoDestination?)null, New: false);
            }
            var amount = PaymentRules.Payable(invoice);
            var channel = await store.ChannelAsync(ct);
            BillingActor.Require(channel is not null && channel.Status == ActiveStatus.ACTIVE, 422, "MOMO_CHANNEL_NOT_ACTIVE");
            MoMoDestination destination;
            TenantPaymentConfiguration? config = null;
            if (invoice.SourceType == InvoiceSourceType.PLATFORM_SUBSCRIPTION)
                destination = await runtime.PlatformAsync(ct);
            else
            {
                BillingActor.Require(invoice.PayeeType == PayeeType.TENANT && invoice.PayeeId == invoice.TenantId, 422, "INVALID_PAYMENT_PAYEE");
                config = await store.DefaultAsync(invoice.PayeeId!.Value, channel!.PaymentChannelId, ct);
                BillingActor.Require(config is not null && config.Status == ActiveStatus.ACTIVE && config.IsDefault &&
                    config.DestinationType == DestinationType.MERCHANT_ACCOUNT && !string.IsNullOrWhiteSpace(config.SecretReference),
                    422, "TENANT_PAYMENT_CONFIGURATION_NOT_AVAILABLE");
                destination = await runtime.DestinationAsync(config!.DestinationReference, config.SecretReference!, ct);
            }
            var intent = new PaymentIntent { PaymentIntentId = Guid.NewGuid(), InvoiceId = invoiceId,
                PaymentChannelId = channel!.PaymentChannelId, TenantPaymentConfigurationId = config?.TenantPaymentConfigurationId,
                DestinationReferenceSnapshot = destination.PartnerCode, ClientRequestId = request.ClientRequestId,
                RequestedAmount = amount, Currency = invoice.Currency, Status = PaymentIntentStatus.CREATED, CreatedAt = Now, UpdatedAt = Now };
            intent.ProviderReference = "BP-" + intent.PaymentIntentId.ToString("N");
            store.AddIntent(intent); await store.SaveAsync(ct);
            return (Intent: intent, Destination: (MoMoDestination?)destination, New: true);
        }, ct);
        if (!prepared.New) return new(PaymentRules.View(prepared.Intent)); // Refresh queries existing order; retries never launch a second charge.
        // External I/O is outside the financial transaction. Persisted CREATED survives ambiguous network outcomes.
        var response = await momo.CreateAsync(prepared.Destination!, Order(prepared.Intent), ct);
        var view = await store.InRequestAsync(request.ClientRequestId, async () =>
        {
            var current = (await store.ByRequestAsync(request.ClientRequestId, ct))!;
            if (current.Status == PaymentIntentStatus.CREATED)
            {
                if (response.ResultCode == 0 || PaymentRules.Pending(response.ResultCode)) current.Status = PaymentIntentStatus.PENDING;
                else if (PaymentRules.FinalFailure(response.ResultCode)) current.Status = PaymentIntentStatus.FAILED;
                current.UpdatedAt = Now; await store.SaveAsync(ct);
            }
            return PaymentRules.View(current);
        }, ct);
        return new(view, view.Status == PaymentIntentStatus.PENDING ? response.PayUrl : null);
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
                invoice.Status, invoice.Currency, invoice.TotalAmount, invoice.PaidAmount,
                invoice.TotalAmount - invoice.PaidAmount, invoice.PaidAt, invoice.Version));
        }, ct);
    }
    public async Task<PaymentIntentView> RefreshAsync(Guid id, CancellationToken ct)
    {
        var intent = await store.IntentAsync(id, ct) ?? throw new BillingException(404, "PAYMENT_INTENT_NOT_FOUND");
        PaymentRules.Access(actor.Identity, await Invoice(intent.InvoiceId, ct), true);
        if (intent.Status is PaymentIntentStatus.SUCCEEDED or PaymentIntentStatus.FAILED) return PaymentRules.View(intent);
        var result = await momo.QueryAsync(await Destination(intent, ct), Order(intent), ct);
        return await Settle(intent.ClientRequestId, result, false, ct);
    }
    public async Task IpnAsync(MoMoIpn request, CancellationToken ct)
    {
        BillingActor.Require(request.OrderId is { Length: > 0 and <= 150 }, 400, "INVALID_MOMO_IPN");
        var intent = await store.ByOrderAsync(request.OrderId!, ct) ?? throw new BillingException(404, "PAYMENT_INTENT_NOT_FOUND");
        var result = await momo.VerifyIpnAsync(await Destination(intent, ct), Order(intent), request, ct);
        await Settle(intent.ClientRequestId, result, true, ct);
    }
    private async Task<PaymentIntentView> Settle(Guid requestId, MoMoVerifiedResult result, bool ipn, CancellationToken ct) =>
        await store.InRequestAsync(requestId, async () =>
        {
            var intent = await store.ByRequestAsync(requestId, ct) ?? throw new BillingException(404, "PAYMENT_INTENT_NOT_FOUND");
            await store.LockInvoiceAsync(intent.InvoiceId, ct);
            var invoice = await Invoice(intent.InvoiceId, ct);
            BillingActor.Require(result.PartnerCode == intent.DestinationReferenceSnapshot && result.OrderId == intent.ProviderReference &&
                (ipn ? result.RequestId == intent.ClientRequestId.ToString("N") : !string.IsNullOrWhiteSpace(result.RequestId)) &&
                result.Amount == intent.RequestedAmount && intent.Currency == invoice.Currency, 409, "MOMO_RESULT_MISMATCH");
            var eventId = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(
                result.PartnerCode + ":" + result.OrderId + ":" + result.TransId.ToString(CultureInfo.InvariantCulture) + ":" + result.ResultCode.ToString(CultureInfo.InvariantCulture))));
            if (ipn && await store.WebhookAsync(eventId, ct) is not null) return PaymentRules.View(intent);
            if (PaymentRules.Succeeded(result.ResultCode))
                await AcceptPayment(intent, invoice, result, ct);
            else if (PaymentRules.FinalFailure(result.ResultCode) && intent.Status is PaymentIntentStatus.CREATED or PaymentIntentStatus.PENDING)
            { intent.Status = PaymentIntentStatus.FAILED; intent.UpdatedAt = Now; }
            if (PaymentRules.Pending(result.ResultCode) && intent.Status == PaymentIntentStatus.CREATED)
            { intent.Status = PaymentIntentStatus.PENDING; intent.UpdatedAt = Now; }
            if (ipn)
            {
                // Deliberately whitelist metadata, never retain signature, credentials, extraData or raw provider response.
                store.AddWebhook(new PaymentWebhookEvent { PaymentWebhookEventId = Guid.NewGuid(), ProviderCode = PaymentProvider.MOMO,
                    ProviderEventId = eventId, EventType = "momo.payment.result", SignatureValid = true, ReceivedAt = Now, ProcessedAt = Now,
                    Status = WebhookStatus.PROCESSED, Payload = JsonSerializer.Serialize(new { result.OrderId, result.TransId, result.ResultCode, result.Amount }) });
            }
            await store.SaveAsync(ct); return PaymentRules.View(intent);
        }, ct);
    private async Task AcceptPayment(PaymentIntent intent, Invoice invoice, MoMoVerifiedResult result, CancellationToken ct)
    {
        BillingActor.Require(result.TransId > 0 && result.ResponseTime > 0, 409, "MOMO_RESULT_MISMATCH");
        var transactionId = result.TransId.ToString(CultureInfo.InvariantCulture);
        await store.LockProviderTransactionAsync(transactionId, ct);
        var previous = await store.TransactionAsync(transactionId, ct);
        if (previous is not null)
        {
            BillingActor.Require(previous.PaymentIntentId == intent.PaymentIntentId && previous.Amount == intent.RequestedAmount &&
                previous.Currency == intent.Currency && previous.Status == PaymentTransactionStatus.SUCCEEDED &&
                intent.Status == PaymentIntentStatus.SUCCEEDED, 409, "MOMO_TRANSACTION_REPLAY_CONFLICT");
            return;
        }
        BillingActor.Require(intent.Status is PaymentIntentStatus.CREATED or PaymentIntentStatus.PENDING, 409, "PAYMENT_INTENT_TERMINAL_CONFLICT");
        BillingActor.Require(PaymentRules.Collectible(invoice.Status) && intent.RequestedAmount <= invoice.TotalAmount - invoice.PaidAmount,
            409, "PAYMENT_OVERPAYMENT_OR_INVOICE_CLOSED");
        var allocated = await store.AllocatedAsync(invoice.InvoiceId, ct);
        BillingActor.Require(allocated == invoice.PaidAmount, 409, "INVOICE_ALLOCATION_INVARIANT_VIOLATION");
        DateTimeOffset occurred;
        try { occurred = DateTimeOffset.FromUnixTimeMilliseconds(result.ResponseTime); }
        catch (ArgumentOutOfRangeException) { throw new BillingException(409, "MOMO_RESULT_MISMATCH"); }
        BillingActor.Require(occurred >= intent.CreatedAt.AddMinutes(-5) && occurred <= Now.AddMinutes(5), 409, "MOMO_RESULT_TIME_INVALID");
        var transaction = new PaymentTransaction { PaymentTransactionId = Guid.NewGuid(), PaymentIntentId = intent.PaymentIntentId,
            PaymentChannelId = intent.PaymentChannelId, ProviderTransactionId = transactionId, TransactionType = TransactionType.PAYMENT,
            Amount = intent.RequestedAmount, Currency = intent.Currency, Status = PaymentTransactionStatus.SUCCEEDED,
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
            Reason = "Verified MOMO payment", ChangedAt = Now };
        store.AddTransition(history, InvoiceEvents.Changed(invoice, history));
    }
}
