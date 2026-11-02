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

namespace BizConnect.BillingPayment.Application.Features.Payments.Commands.PaymentCloseUnpaidCheckouts;
public sealed class PaymentCloseUnpaidCheckoutsCommandHandler(IPaymentStore storePaymentStore, IPayOsClient payOs, TimeProvider clock, MediatR.IMediator destinations) : IRequestHandler<PaymentCloseUnpaidCheckoutsCommand, MediatR.Unit>
{
    private DateTimeOffset Now => InvoiceRules.Utc(clock.GetUtcNow());

    public async Task<MediatR.Unit> Handle(PaymentCloseUnpaidCheckoutsCommand command, CancellationToken ct)
    {
        var invoice = command.invoice;
        BillingActor.Require(invoice.PaidAmount == 0, 409, "SUBSCRIPTION_PAYMENT_ALREADY_COLLECTED");
        foreach (var intent in await storePaymentStore.InvoiceIntentsAsync(invoice.InvoiceId, ct))
        {
            BillingActor.Require(intent.Status != PaymentIntentStatus.SUCCEEDED && !(intent.ProviderAmountPaid > 0), 409, "SUBSCRIPTION_PAYMENT_ALREADY_COLLECTED");
            var destination = await destinations.Send(new BizConnect.BillingPayment.Application.Features.Payments.Queries.PaymentDestinationResolve.PaymentDestinationResolveQuery(intent), ct);
            var state = await payOs.QueryAsync(destination, OrderCode(intent), ct);
            ValidateCancellation(intent, state, "SUBSCRIPTION");
            if (state.Status is not ("CANCELLED" or "EXPIRED"))
            {
                state = await payOs.CancelAsync(destination, OrderCode(intent), ct);
                ValidateCancellation(intent, state, "SUBSCRIPTION");
            }

            BillingActor.Require(state.Status is "CANCELLED" or "EXPIRED", 409, "SUBSCRIPTION_PAYMENT_CANCELLATION_PENDING");
            intent.Status = state.Status == "EXPIRED" ? PaymentIntentStatus.EXPIRED : PaymentIntentStatus.CANCELLED;
            intent.ProviderStatus = state.Status;
            intent.ProviderAmountPaid = state.AmountPaid;
            intent.UpdatedAt = Now;
            intent.ProviderSyncedAt = Now;
            if (state.Details is not null)
                CaptureDetails(intent, state.Details);
        }

        return MediatR.Unit.Value;
    }
}
