using BizConnect.BillingPayment.Application.Features.Payments;
using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.Domain.Policies;
using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using MediatR;
using static BizConnect.BillingPayment.Application.Features.Payments.PaymentProviderRules;

namespace BizConnect.BillingPayment.Application.Features.Payments.Commands.PaymentLaunchCreated;
public sealed class PaymentLaunchCreatedCommandHandler(MediatR.IMediator mediator, IPaymentStore storePaymentStore, IPayOsRuntime payOsRuntime, IPayOsClient payOs, TimeProvider clock, IPaymentActivityGuard activity) : IRequestHandler<PaymentLaunchCreatedCommand, PaymentLaunch>
{
    private DateTimeOffset Now => InvoiceRules.Utc(clock.GetUtcNow());

    public async Task<PaymentLaunch> Handle(PaymentLaunchCreatedCommand command, CancellationToken ct)
    {
        var invoiceId = command.invoiceId;
        var intent = command.intent;
        var destination = command.destination;
        var request = command.request;
        var initial = command.initial;
        string? payUrl = null;
        var view = await storePaymentStore.InRequestAsync(intent.ClientRequestId, async () =>
        {
            await storePaymentStore.LockInvoiceAsync(invoiceId, ct);
            var invoice = await mediator.Send(new BizConnect.BillingPayment.Application.Features.Payments.Queries.PaymentInvoice.PaymentInvoiceQuery(invoiceId), ct);
            BillingActor.Require(PaymentRules.Collectible(invoice.Status), 409, "INVOICE_NOT_PAYABLE");
            BillingActor.Require(invoice.SourceType != InvoiceSourceType.EVENT_FEE || invoice.DueAt is null || invoice.DueAt > Now, 409, "EVENT_PAYMENT_HOLD_EXPIRED");
            var current = (await storePaymentStore.ByRequestAsync(intent.ClientRequestId, ct))!;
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
                await storePaymentStore.SaveAsync(ct);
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
