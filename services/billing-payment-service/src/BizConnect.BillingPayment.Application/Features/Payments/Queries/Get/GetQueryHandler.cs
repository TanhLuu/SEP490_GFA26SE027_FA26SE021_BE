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

namespace BizConnect.BillingPayment.Application.Features.Payments.Queries.Get;
public sealed class GetQueryHandler(MediatR.IMediator mediator, IPaymentStore storePaymentStore, IBillingActor actor, TimeProvider clock) : IRequestHandler<GetQuery, PaymentStatusView>
{
    public async Task<PaymentStatusView> Handle(GetQuery command, CancellationToken ct)
    {
        var id = command.Id;
        var known = await storePaymentStore.IntentAsync(id, ct) ?? throw new BillingException(404, "PAYMENT_INTENT_NOT_FOUND");
        return await storePaymentStore.InRequestAsync(known.ClientRequestId, async () =>
        {
            await storePaymentStore.LockInvoiceAsync(known.InvoiceId, ct);
            var intent = (await storePaymentStore.ByRequestAsync(known.ClientRequestId, ct))!;
            var invoice = await mediator.Send(new BizConnect.BillingPayment.Application.Features.Payments.Queries.PaymentInvoice.PaymentInvoiceQuery(intent.InvoiceId), ct);
            PaymentRules.Access(actor.Identity, invoice, false);
            // Payer-scoped financial projection, not access to generic invoice administration.
            // Shared transaction locks read a consistent committed intent/invoice settlement snapshot.
            return new PaymentStatusView(PaymentRules.View(intent), new InvoicePaymentView(invoice.InvoiceId, invoice.Status, invoice.TotalAmount, invoice.PaidAmount, invoice.Status == InvoiceStatus.VOID ? 0 : invoice.TotalAmount - invoice.PaidAmount, invoice.PaidAt, invoice.Version, invoice.SourceType, invoice.SourceId, invoice.TenantId, invoice.InvoiceNumber, invoice.IssuedAt, invoice.DueAt));
        }, ct);
    }
}
