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

namespace BizConnect.BillingPayment.Application.Features.Payments.Commands.PaymentCloseReceivableInvoice;
public sealed class PaymentCloseReceivableInvoiceCommandHandler(MediatR.IMediator mediator, IBillingActor actor, TimeProvider clock) : IRequestHandler<PaymentCloseReceivableInvoiceCommand, MediatR.Unit>
{
    public async Task<MediatR.Unit> Handle(PaymentCloseReceivableInvoiceCommand command, CancellationToken ct)
    {
        var invoice = command.invoice;
        PaymentRules.Receiver(actor.Identity, invoice);
        await mediator.Send(new BizConnect.BillingPayment.Application.Features.Payments.Commands.PaymentCloseUnpaidCheckouts.PaymentCloseUnpaidCheckoutsCommand(invoice), ct);
        return MediatR.Unit.Value;
    }
}
