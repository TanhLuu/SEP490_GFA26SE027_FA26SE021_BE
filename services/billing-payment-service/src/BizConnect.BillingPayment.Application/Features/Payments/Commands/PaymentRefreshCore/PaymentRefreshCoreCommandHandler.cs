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

namespace BizConnect.BillingPayment.Application.Features.Payments.Commands.PaymentRefreshCore;
public sealed class PaymentRefreshCoreCommandHandler(MediatR.IMediator mediator, IPayOsClient payOs, TimeProvider clock, MediatR.IMediator destinations) : IRequestHandler<PaymentRefreshCoreCommand, PaymentIntentView>
{
    private DateTimeOffset Now => InvoiceRules.Utc(clock.GetUtcNow());

    public async Task<PaymentIntentView> Handle(PaymentRefreshCoreCommand command, CancellationToken ct)
    {
        var intent = command.intent;
        BillingActor.Require(await destinations.Send(new BizConnect.BillingPayment.Application.Features.Payments.Queries.PaymentDestinationProvider.PaymentDestinationProviderQuery(intent), ct) == PaymentProvider.PAYOS, 422, "PAYMENT_CHANNEL_UNAVAILABLE");
        var destination = await destinations.Send(new BizConnect.BillingPayment.Application.Features.Payments.Queries.PaymentDestinationResolve.PaymentDestinationResolveQuery(intent), ct);
        var state = await payOs.QueryAsync(destination, OrderCode(intent), ct);
        var invoice = await mediator.Send(new BizConnect.BillingPayment.Application.Features.Payments.Queries.PaymentInvoice.PaymentInvoiceQuery(intent.InvoiceId), ct);
        if (invoice.DueAt <= Now && invoice.PaidAmount == 0 && state.AmountPaid == 0 && state.Status is "PENDING" or "PROCESSING")
        {
            ValidateCancellation(intent, state, "SUBSCRIPTION");
            state = await payOs.CancelAsync(destination, OrderCode(intent), ct);
        }

        return await mediator.Send(new BizConnect.BillingPayment.Application.Features.Payments.Commands.PaymentSettle.PaymentSettleCommand(intent.ClientRequestId, VerifiedPayment.FromPayOs(destination.ClientId, state), false), ct);
    }
}
