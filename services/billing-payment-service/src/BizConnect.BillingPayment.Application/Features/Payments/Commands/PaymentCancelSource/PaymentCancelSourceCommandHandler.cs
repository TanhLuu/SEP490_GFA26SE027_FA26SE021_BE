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

namespace BizConnect.BillingPayment.Application.Features.Payments.Commands.PaymentCancelSource;
public sealed class PaymentCancelSourceCommandHandler(MediatR.IMediator mediator, IPaymentStore storePaymentStore, IPaymentSettlementStore storePaymentSettlementStore, TimeProvider clock) : IRequestHandler<PaymentCancelSourceCommand, PaymentCancellationView>
{
    private DateTimeOffset Now => InvoiceRules.Utc(clock.GetUtcNow());

    public async Task<PaymentCancellationView> Handle(PaymentCancelSourceCommand command, CancellationToken ct)
    {
        var tenant = command.tenant;
        var subscription = command.subscription;
        var invoiceId = command.invoiceId;
        var request = command.request;
        var company = command.company;
        BillingActor.Require(request.ClientRequestId != Guid.Empty && !string.IsNullOrWhiteSpace(request.Reason) && request.Reason.Length <= 2000, 400, "INVALID_SUBSCRIPTION_CANCELLATION");
        return await storePaymentStore.InRequestAsync(request.ClientRequestId, async () =>
        {
            await storePaymentStore.LockInvoiceAsync(invoiceId, ct);
            var invoice = await mediator.Send(new BizConnect.BillingPayment.Application.Features.Payments.Queries.PaymentInvoice.PaymentInvoiceQuery(invoiceId), ct);
            var sameSource = invoice.SourceId == subscription && invoice.TenantId == tenant && (company is null ? invoice.SourceType == InvoiceSourceType.PLATFORM_SUBSCRIPTION && invoice.PayerType == PayerType.TENANT && invoice.PayerId == tenant && invoice.PayeeType == PayeeType.PLATFORM && invoice.PayeeId is null : invoice.SourceType == InvoiceSourceType.MEMBERSHIP_FEE && invoice.PayerType == PayerType.COMPANY && invoice.PayerId == company && invoice.PayeeType == PayeeType.TENANT && invoice.PayeeId == tenant);
            BillingActor.Require(sameSource, 403, company is null ? "PLATFORM_PAYMENT_SOURCE_MISMATCH" : "MEMBERSHIP_PAYMENT_SOURCE_MISMATCH");
            BillingActor.Require(invoice.PaidAmount == 0 && invoice.Status != InvoiceStatus.PAID, 409, "SUBSCRIPTION_PAYMENT_ALREADY_COLLECTED");
            var knownIntents = await storePaymentStore.InvoiceIntentsAsync(invoice.InvoiceId, ct);
            var alreadyClosed = invoice.Status == InvoiceStatus.VOID && knownIntents.All(i => i.Status is PaymentIntentStatus.CANCELLED or PaymentIntentStatus.EXPIRED && i.ProviderAmountPaid == 0 && i.ProviderSyncedAt is not null);
            if (!alreadyClosed)
                await mediator.Send(new BizConnect.BillingPayment.Application.Features.Payments.Commands.PaymentCloseUnpaidCheckouts.PaymentCloseUnpaidCheckoutsCommand(invoice), ct);
            if (invoice.Status != InvoiceStatus.VOID)
            {
                var history = InvoiceRules.Transition(invoice, InvoiceStatus.VOID, invoice.Version, Now, ActorType.SYSTEM, null, request.Reason.Trim());
                storePaymentSettlementStore.AddTransition(history, InvoiceEvents.Changed(invoice, history));
            }

            await storePaymentStore.SaveAsync(ct);
            return new PaymentCancellationView(invoice.InvoiceId, invoice.Status);
        }, ct);
    }
}
