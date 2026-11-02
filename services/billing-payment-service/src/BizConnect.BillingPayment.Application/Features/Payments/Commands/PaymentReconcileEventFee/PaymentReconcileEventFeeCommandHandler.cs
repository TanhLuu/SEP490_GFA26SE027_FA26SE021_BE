using BizConnect.BillingPayment.Application.Features.Payments;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.Domain.Policies;
using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using MediatR;
using static BizConnect.BillingPayment.Application.Features.Payments.PaymentProviderRules;

namespace BizConnect.BillingPayment.Application.Features.Payments.Commands.PaymentReconcileEventFee;
public sealed class PaymentReconcileEventFeeCommandHandler(MediatR.IMediator mediator, IPaymentStore storePaymentStore, IEventFeeCancellationStore storeEventFeeCancellationStore, IPayOsClient payOs, TimeProvider clock, MediatR.IMediator destinations) : IRequestHandler<PaymentReconcileEventFeeCommand, MediatR.Unit>
{
    public async Task<MediatR.Unit> Handle(PaymentReconcileEventFeeCommand command, CancellationToken ct)
    {
        var tenant = command.tenant;
        var registration = command.registration;
        var caller = command.caller;
        caller.EventFeeCaller(tenant, "billing.event-fee.read");
        var invoices = await storeEventFeeCancellationStore.EventFeeInvoicesAsync(tenant, [registration], ct);
        foreach (var invoice in invoices)
        {
            var intents = await storePaymentStore.InvoiceIntentsAsync(invoice.InvoiceId, ct);
            foreach (var intent in intents.Where(i => i.Status is PaymentIntentStatus.CREATED or PaymentIntentStatus.PENDING).ToArray())
            {
                var destination = await destinations.Send(new BizConnect.BillingPayment.Application.Features.Payments.Queries.PaymentDestinationResolve.PaymentDestinationResolveQuery(intent), ct);
                var state = await payOs.QueryAsync(destination, OrderCode(intent), ct);
                await mediator.Send(new BizConnect.BillingPayment.Application.Features.Payments.Commands.PaymentSettle.PaymentSettleCommand(intent.ClientRequestId, VerifiedPayment.FromPayOs(destination.ClientId, state), false), ct);
            }
        }

        return MediatR.Unit.Value;
    }
}
