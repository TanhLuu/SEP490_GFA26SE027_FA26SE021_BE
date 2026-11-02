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

namespace BizConnect.BillingPayment.Application.Features.Payments.Commands.PaymentCreateCore;
public sealed class PaymentCreateCoreCommandHandler(MediatR.IMediator mediator, IPaymentStore storePaymentStore, IPaymentConfigurationStore storePaymentConfigurationStore, IBillingActor actor, IPayOsRuntime payOsRuntime, IPayOsClient payOs, TimeProvider clock, MediatR.IMediator destinations, IPaymentActivityGuard activity) : IRequestHandler<PaymentCreateCoreCommand, PaymentLaunch>
{
    private DateTimeOffset Now => InvoiceRules.Utc(clock.GetUtcNow());

    public async Task<PaymentLaunch> Handle(PaymentCreateCoreCommand command, CancellationToken ct)
    {
        var invoiceId = command.invoiceId;
        var request = command.request;
        var platformTenant = command.platformTenant;
        var platformSource = command.platformSource;
        BillingActor.Require(invoiceId != Guid.Empty && request.ClientRequestId != Guid.Empty, 400, "INVALID_PAYMENT_REQUEST");
        PaymentRules.ReturnPath(request.ReturnPath);
        var prepared = await storePaymentStore.InRequestAsync(request.ClientRequestId, async () =>
        {
            await storePaymentStore.LockInvoiceAsync(invoiceId, ct);
            var invoice = await mediator.Send(new BizConnect.BillingPayment.Application.Features.Payments.Queries.PaymentInvoice.PaymentInvoiceQuery(invoiceId), ct);
            if (platformTenant is null)
                PaymentRules.Access(actor.Identity, invoice, true);
            else
                BillingActor.Require(invoice.SourceType == InvoiceSourceType.PLATFORM_SUBSCRIPTION && invoice.SourceId == platformSource && invoice.TenantId == platformTenant && invoice.PayerType == PayerType.TENANT && invoice.PayerId == platformTenant && invoice.PayeeType == PayeeType.PLATFORM && invoice.PayeeId == null, 403, "PLATFORM_PAYMENT_SOURCE_MISMATCH");
            var existing = await storePaymentStore.ByRequestAsync(request.ClientRequestId, ct);
            if (existing is not null)
            {
                BillingActor.Require(existing.InvoiceId == invoiceId, 409, "PAYMENT_REQUEST_CONFLICT");
                return (Intent: existing, Destination: (PayOsDestination? )null, New: false);
            }

            BillingActor.Require(invoice.SourceType != InvoiceSourceType.EVENT_FEE || invoice.DueAt is null || invoice.DueAt > Now, 409, "EVENT_PAYMENT_HOLD_EXPIRED");
            BillingActor.Require(invoice.DueAt is null || invoice.DueAt > Now, 409, "PAYMENT_DEADLINE_EXPIRED");
            // Owner-service reads are authoritative; an earlier intent still settles or replays normally.
            await activity.EnsureAsync(invoice, ct);
            var amount = PaymentRules.Payable(invoice);
            var attempts = await storePaymentStore.InvoiceIntentsAsync(invoiceId, ct);
            BillingActor.Require(!attempts.Any(i => i.Status != PaymentIntentStatus.SUCCEEDED && i.ProviderAmountPaid > 0), 409, "PAYMENT_REQUIRES_RECONCILIATION");
            var open = attempts.Where(i => i.Status is PaymentIntentStatus.CREATED or PaymentIntentStatus.PENDING).ToArray();
            BillingActor.Require(open.Length <= 1, 409, "PAYMENT_REQUIRES_RECONCILIATION");
            if (open.Length == 1)
                return (Intent: open[0], Destination: (PayOsDestination? )null, New: false);
            PaymentChannel? channel;
            TenantPaymentConfiguration? config = null;
            if (invoice.SourceType == InvoiceSourceType.PLATFORM_SUBSCRIPTION)
            {
                channel = await storePaymentConfigurationStore.ChannelAsync(ct);
                BillingActor.Require(channel is not null && channel.Status == ActiveStatus.ACTIVE, 422, "PAYOS_CHANNEL_NOT_ACTIVE");
            }
            else
            {
                BillingActor.Require(invoice.PayeeType == PayeeType.TENANT && invoice.PayeeId == invoice.TenantId, 422, "INVALID_PAYMENT_PAYEE");
                var defaults = await storePaymentConfigurationStore.DefaultsForTenantAsync(invoice.PayeeId!.Value, ct);
                if (defaults.Count > 1)
                    throw new BillingException(409, "TENANT_PAYMENT_SELECTION_AMBIGUOUS");
                config = defaults.SingleOrDefault();
                BillingActor.Require(config is not null && config.Status == ActiveStatus.ACTIVE && config.IsDefault && config.DestinationType == DestinationType.MERCHANT_ACCOUNT && !string.IsNullOrWhiteSpace(config.SecretReference), 422, "TENANT_PAYMENT_CONFIGURATION_NOT_AVAILABLE");
                channel = await storePaymentConfigurationStore.ChannelByIdAsync(config!.PaymentChannelId, ct);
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
            await destinations.Send(new BizConnect.BillingPayment.Application.Features.Payments.Commands.PaymentDestinationBindSnapshot.PaymentDestinationBindSnapshotCommand(intent, destination.SecretReference, config, invoice.PayeeId, provider), ct);
            // A random JavaScript-safe order code (unique index on provider_reference).
            intent.ProviderReference = RandomOrderCode().ToString(CultureInfo.InvariantCulture);
            storePaymentStore.AddIntent(intent);
            await storePaymentStore.SaveAsync(ct);
            return (Intent: intent, Destination: (PayOsDestination? )destination, New: true);
        }, ct);
        if (!prepared.New)
        {
            var intent = prepared.Intent;
            if (intent.Status is not (PaymentIntentStatus.CREATED or PaymentIntentStatus.PENDING))
                return new(PaymentRules.View(intent));
            var invoice = await mediator.Send(new BizConnect.BillingPayment.Application.Features.Payments.Queries.PaymentInvoice.PaymentInvoiceQuery(invoiceId), ct);
            if (!PaymentRules.Collectible(invoice.Status))
                return new(PaymentRules.View(intent));
            // A stored link may have been cancelled on the PayOS page or expired there: always ask PayOS first, so
            // a dead link is never handed out again. A finished attempt is returned as such and the client starts anew.
            if (invoice.DueAt <= Now)
                return new(await mediator.Send(new BizConnect.BillingPayment.Application.Features.Payments.Commands.PaymentRefreshCore.PaymentRefreshCoreCommand(intent), ct));
            var destination = await destinations.Send(new BizConnect.BillingPayment.Application.Features.Payments.Queries.PaymentDestinationResolve.PaymentDestinationResolveQuery(intent), ct);
            PayOsPaymentState state;
            try
            {
                state = await payOs.QueryAsync(destination, OrderCode(intent), ct);
            }
            catch (BillingException missing)when (missing.Code == "PAYOS_ORDER_NOT_FOUND" && intent.Status == PaymentIntentStatus.CREATED && string.IsNullOrWhiteSpace(intent.CheckoutUrl) && intent.ProviderSyncedAt is null && intent.ProviderAmountPaid is null or 0)
            {
                // The reservation survived an interrupted/failed create, but PayOS has no such order.
                // Retry the same order under the invoice lock; never allocate a second payable order.
                return await mediator.Send(new BizConnect.BillingPayment.Application.Features.Payments.Commands.PaymentLaunchCreated.PaymentLaunchCreatedCommand(invoiceId, intent, destination, request, platformSource is not null), ct);
            }
            catch (BillingException unreachable)when (!string.IsNullOrWhiteSpace(intent.CheckoutUrl) && (unreachable.Status == 503 || unreachable.Code is "PAYOS_UNAVAILABLE" or "PAYOS_TIMEOUT" or "PAYOS_HTTP_ERROR"))
            {
                // PayOS cannot answer: nothing proves the link dead, and nobody can pay elsewhere meanwhile.
                return new(PaymentRules.View(intent), intent.CheckoutUrl);
            }

            var recovered = await mediator.Send(new BizConnect.BillingPayment.Application.Features.Payments.Commands.PaymentSettle.PaymentSettleCommand(intent.ClientRequestId, VerifiedPayment.FromPayOs(destination.ClientId, state), false), ct);
            if (recovered.Status is not (PaymentIntentStatus.CREATED or PaymentIntentStatus.PENDING))
                return new(recovered);
            if (string.IsNullOrWhiteSpace(intent.CheckoutUrl) && !string.IsNullOrWhiteSpace(state.CheckoutUrl))
            {
                await storePaymentStore.InRequestAsync(intent.ClientRequestId, async () =>
                {
                    await storePaymentStore.LockInvoiceAsync(invoiceId, ct);
                    var current = (await storePaymentStore.ByRequestAsync(intent.ClientRequestId, ct))!;
                    current.CheckoutUrl = state.CheckoutUrl;
                    await storePaymentStore.SaveAsync(ct);
                    return true;
                }, ct);
            }

            intent = (await storePaymentStore.ByRequestAsync(intent.ClientRequestId, ct))!;
            return new(PaymentRules.View(intent), intent.Status is PaymentIntentStatus.CREATED or PaymentIntentStatus.PENDING ? intent.CheckoutUrl : null);
        }

        return await mediator.Send(new BizConnect.BillingPayment.Application.Features.Payments.Commands.PaymentLaunchCreated.PaymentLaunchCreatedCommand(invoiceId, prepared.Intent, prepared.Destination!, request, platformSource is not null), ct);
    }
}
