using BizConnect.BillingPayment.Application.Abstractions.Messaging;
using BizConnect.BillingPayment.Application.Payments;
using MediatR;

namespace BizConnect.BillingPayment.Application.Features.Payments.Queries.CheckoutSummary;

public sealed record CheckoutSummaryQuery(Guid InvoiceId) : IQuery<InvoiceCheckoutSummary>;

public sealed class CheckoutSummaryQueryHandler(PaymentService service)
    : IRequestHandler<CheckoutSummaryQuery, InvoiceCheckoutSummary>
{
    public Task<InvoiceCheckoutSummary> Handle(CheckoutSummaryQuery request, CancellationToken ct) =>
        service.CheckoutSummaryAsync(request.InvoiceId, ct);
}
