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

namespace BizConnect.BillingPayment.Application.Features.Payments.Commands.PaymentCancelEventFees;
public sealed class PaymentCancelEventFeesCommandHandler(MediatR.IMediator mediator, IPaymentStore storePaymentStore, IPaymentSettlementStore storePaymentSettlementStore, IEventFeeCancellationStore storeEventFeeCancellationStore, IPayOsClient payOs, TimeProvider clock, MediatR.IMediator destinations) : IRequestHandler<PaymentCancelEventFeesCommand, MediatR.Unit>
{
    private DateTimeOffset Now => InvoiceRules.Utc(clock.GetUtcNow());

    public async Task<MediatR.Unit> Handle(PaymentCancelEventFeesCommand command, CancellationToken ct)
    {
        var tenant = command.tenant;
        var operation = command.operation;
        var registrations = command.registrations;
        var caller = command.caller;
        caller.EventFeeCaller(tenant, "billing.event-fee.create");
        BillingActor.Require(operation != Guid.Empty && registrations.Count is> 0 and <= 10000 && !registrations.Contains(Guid.Empty), 400, "INVALID_EVENT_CANCELLATION");
        await storePaymentStore.InRequestAsync(operation, async () =>
        {
            var known = await storeEventFeeCancellationStore.EventFeeInvoicesAsync(tenant, registrations, ct);
            foreach (var id in known.Select(i => i.InvoiceId).Order())
                await storePaymentStore.LockInvoiceAsync(id, ct);
            // Source creation is serialized by Community's event lock; reload invoice state after financial locks.
            foreach (var row in known.OrderBy(i => i.InvoiceId))
            {
                var invoice = await mediator.Send(new BizConnect.BillingPayment.Application.Features.Payments.Queries.PaymentInvoice.PaymentInvoiceQuery(row.InvoiceId), ct);
                BillingActor.Require(invoice.PayerType == PayerType.COMPANY && invoice.PayeeType == PayeeType.TENANT && invoice.PayeeId == tenant, 409, "EVENT_INVOICE_SOURCE_MISMATCH");
                BillingActor.Require(invoice.PaidAmount == 0 && invoice.Status != InvoiceStatus.PAID, 409, "EVENT_PAYMENT_ALREADY_COLLECTED");
                foreach (var intent in await storePaymentStore.InvoiceIntentsAsync(invoice.InvoiceId, ct))
                {
                    // Failed intents are queried too: a local failure is not evidence that no bank transfer occurred.
                    var destination = await destinations.Send(new BizConnect.BillingPayment.Application.Features.Payments.Queries.PaymentDestinationResolve.PaymentDestinationResolveQuery(intent), ct);
                    var state = await payOs.QueryAsync(destination, OrderCode(intent), ct);
                    ValidateCancellation(intent, state);
                    if (state.Status is not ("CANCELLED" or "EXPIRED"))
                    {
                        state = await payOs.CancelAsync(destination, OrderCode(intent), ct);
                        ValidateCancellation(intent, state);
                    }

                    BillingActor.Require(state.Status is "CANCELLED" or "EXPIRED", 409, "EVENT_PAYMENT_CANCELLATION_PENDING");
                    intent.Status = state.Status == "EXPIRED" ? PaymentIntentStatus.EXPIRED : PaymentIntentStatus.CANCELLED;
                    intent.ProviderStatus = state.Status;
                    intent.ProviderAmountPaid = state.AmountPaid;
                    intent.UpdatedAt = Now;
                    intent.ProviderSyncedAt = Now;
                    if (state.Details is not null)
                        CaptureDetails(intent, state.Details);
                }

                if (invoice.Status == InvoiceStatus.VOID)
                    continue;
                var history = InvoiceRules.Transition(invoice, InvoiceStatus.VOID, invoice.Version, Now, ActorType.SYSTEM, null, "Unpaid event registration cancelled");
                storePaymentSettlementStore.AddTransition(history, InvoiceEvents.Changed(invoice, history));
            }

            await storePaymentStore.SaveAsync(ct);
            return true;
        }, ct);
        return MediatR.Unit.Value;
    }
}
