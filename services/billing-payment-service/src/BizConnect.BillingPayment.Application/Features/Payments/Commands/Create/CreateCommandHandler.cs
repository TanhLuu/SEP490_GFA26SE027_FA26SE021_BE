using BizConnect.BillingPayment.Application.Features.Payments;
using BizConnect.BillingPayment.Application.Features.Payments;
using MediatR;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.Domain.Policies;
using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using static BizConnect.BillingPayment.Application.Features.Payments.PaymentProviderRules;

namespace BizConnect.BillingPayment.Application.Features.Payments.Commands.Create;
public sealed class CreateCommandHandler(PaymentCheckoutActions checkout, TimeProvider clock) : IRequestHandler<CreateCommand, PaymentLaunch>
{
    public Task<PaymentLaunch> Handle(CreateCommand command, CancellationToken ct)
    {
        var invoiceId = command.InvoiceId;
        var request = command.Request;
        return checkout.CreateAsync(invoiceId, request, null, null, ct);
    }
}
