using BizConnect.BillingPayment.Application.Features.Payments;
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
public sealed class RefreshCommandHandler(PaymentSettlementActions settlement, IPaymentStore storePaymentStore, IBillingActor actor, TimeProvider clock) : IRequestHandler<RefreshCommand, PaymentIntentView>
{
    public async Task<PaymentIntentView> Handle(RefreshCommand command, CancellationToken ct)
    {
        var id = command.Id;
        var intent = await storePaymentStore.IntentAsync(id, ct) ?? throw new BillingException(404, "PAYMENT_INTENT_NOT_FOUND");
        PaymentRules.Access(actor.Identity, await settlement.InvoiceAsync(intent.InvoiceId, ct), false);
        return await settlement.RefreshAsync(intent, ct);
    }
}
