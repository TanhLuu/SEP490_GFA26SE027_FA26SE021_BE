using BizConnect.BillingPayment.Application.Features.Payments;
using MediatR;
using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.Domain.Policies;
using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using static BizConnect.BillingPayment.Application.Features.Payments.PaymentProviderRules;

namespace BizConnect.BillingPayment.Application.Features.Payments.Commands.Refresh;
public sealed class RefreshCommandHandler(MediatR.IMediator mediator, IPaymentStore storePaymentStore, IBillingActor actor, TimeProvider clock) : IRequestHandler<RefreshCommand, PaymentIntentView>
{
    public async Task<PaymentIntentView> Handle(RefreshCommand command, CancellationToken ct)
    {
        var id = command.Id;
        var intent = await storePaymentStore.IntentAsync(id, ct) ?? throw new BillingException(404, "PAYMENT_INTENT_NOT_FOUND");
        PaymentRules.Access(actor.Identity, await mediator.Send(new BizConnect.BillingPayment.Application.Features.Payments.Queries.PaymentInvoice.PaymentInvoiceQuery(intent.InvoiceId), ct), false);
        return await mediator.Send(new BizConnect.BillingPayment.Application.Features.Payments.Commands.PaymentRefreshCore.PaymentRefreshCoreCommand(intent), ct);
    }
}
