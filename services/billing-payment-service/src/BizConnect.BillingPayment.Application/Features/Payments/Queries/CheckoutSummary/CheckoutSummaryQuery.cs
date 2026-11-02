using BizConnect.BillingPayment.Application.Features.Payments;
using BizConnect.BillingPayment.Application.Abstractions.Messaging;
using MediatR;
using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.Domain.Policies;
using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using static BizConnect.BillingPayment.Application.Features.Payments.PaymentProviderRules;

namespace BizConnect.BillingPayment.Application.Features.Payments.Queries.CheckoutSummary;
public sealed record CheckoutSummaryQuery(Guid InvoiceId) : IQuery<InvoiceCheckoutSummary>;
public sealed class CheckoutSummaryQueryHandler(MediatR.IMediator mediator, IBillingActor actor, TimeProvider clock) : IRequestHandler<CheckoutSummaryQuery, InvoiceCheckoutSummary>
{
    public async Task<InvoiceCheckoutSummary> Handle(CheckoutSummaryQuery command, CancellationToken ct)
    {
        var invoiceId = command.InvoiceId;
        var invoice = await mediator.Send(new BizConnect.BillingPayment.Application.Features.Payments.Queries.PaymentInvoice.PaymentInvoiceQuery(invoiceId), ct);
        PaymentRules.Access(actor.Identity, invoice, false);
        return new(invoice.InvoiceId, invoice.Status, invoice.TotalAmount, invoice.PaidAmount, invoice.Status == InvoiceStatus.VOID ? 0 : Math.Max(0, invoice.TotalAmount - invoice.PaidAmount), invoice.DueAt, invoice.DiscountAmount, invoice.DiscountDescription, invoice.InvoiceNumber, invoice.IssuedAt);
    }
}
