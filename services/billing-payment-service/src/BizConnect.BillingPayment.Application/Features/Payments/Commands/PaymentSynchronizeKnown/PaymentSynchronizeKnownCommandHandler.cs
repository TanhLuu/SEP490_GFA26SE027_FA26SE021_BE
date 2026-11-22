using BizConnect.BillingPayment.Application.Features.Payments;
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

namespace BizConnect.BillingPayment.Application.Features.Payments.Commands.PaymentSynchronizeKnown;
public sealed class PaymentSynchronizeKnownCommandHandler(PaymentSettlementActions settlement, IPaymentStore storePaymentStore, TimeProvider clock) : IRequestHandler<PaymentSynchronizeKnownCommand, MediatR.Unit>
{
    private DateTimeOffset Now => InvoiceRules.Utc(clock.GetUtcNow());

    public async Task<MediatR.Unit> Handle(PaymentSynchronizeKnownCommand command, CancellationToken ct)
    {
        var id = command.id;
        var intent = await storePaymentStore.IntentAsync(id, ct) ?? throw new BillingException(404, "PAYMENT_INTENT_NOT_FOUND");
        try
        {
            await settlement.RefreshAsync(intent, ct);
        }
        catch
        {
            // Back off failed queries too, so one unavailable merchant cannot starve other invoices.
            if (!ct.IsCancellationRequested)
                await storePaymentStore.InRequestAsync(intent.ClientRequestId, async () =>
                {
                    await storePaymentStore.LockInvoiceAsync(intent.InvoiceId, ct);
                    var current = await storePaymentStore.ByRequestAsync(intent.ClientRequestId, ct);
                    if (current is not null)
                    {
                        current.UpdatedAt = Now;
                        await storePaymentStore.SaveAsync(ct);
                    }

                    return true;
                }, ct);
            throw;
        }

        return MediatR.Unit.Value;
    }
}
