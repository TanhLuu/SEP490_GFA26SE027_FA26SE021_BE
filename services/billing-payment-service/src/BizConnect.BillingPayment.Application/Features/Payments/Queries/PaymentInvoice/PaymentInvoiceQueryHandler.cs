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

namespace BizConnect.BillingPayment.Application.Features.Payments.Queries.PaymentInvoice;
public sealed class PaymentInvoiceQueryHandler(IPaymentStore storePaymentStore, TimeProvider clock) : IRequestHandler<PaymentInvoiceQuery, Invoice>
{
    public async Task<Invoice> Handle(PaymentInvoiceQuery command, CancellationToken ct)
    {
        var id = command.id;
        return await storePaymentStore.InvoiceAsync(id, ct) ?? throw new BillingException(404, "INVOICE_NOT_FOUND");
    }
}
