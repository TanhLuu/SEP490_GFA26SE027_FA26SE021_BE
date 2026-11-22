using BizConnect.BillingPayment.Application.Features.FinancialLifecycle;
using BizConnect.BillingPayment.Application.Abstractions.Messaging;
using MediatR;
using BizConnect.BillingPayment.Application.Features.Payments;
using BizConnect.BillingPayment.Application.Common;

namespace BizConnect.BillingPayment.Application.Features.FinancialLifecycle.Queries.PaymentAttempts;
public sealed record PaymentAttemptsQuery(Guid InvoiceId) : IQuery<IReadOnlyList<PaymentAttemptView>>;
public sealed class PaymentAttemptsQueryHandler(IFinancialStore storeFinancialStore, IFinancialHistoryStore storeFinancialHistoryStore, IBillingActor actor) : IRequestHandler<PaymentAttemptsQuery, IReadOnlyList<PaymentAttemptView>>
{
    public async Task<IReadOnlyList<PaymentAttemptView>> Handle(PaymentAttemptsQuery command, CancellationToken ct)
    {
        var invoiceId = command.InvoiceId;
        var invoice = await storeFinancialStore.InvoiceAsync(invoiceId, ct) ?? throw new BillingException(404, "INVOICE_NOT_FOUND");
        PaymentRules.Access(actor.Identity, invoice, false);
        return await storeFinancialHistoryStore.PaymentAttemptsAsync(invoiceId, ct);
    }
}
