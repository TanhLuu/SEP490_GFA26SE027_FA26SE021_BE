using BizConnect.BillingPayment.Application.Abstractions.Messaging;
using BizConnect.BillingPayment.Application.Finance;
using MediatR;

namespace BizConnect.BillingPayment.Application.Features.FinancialLifecycle.Queries.PaymentAttempts;

public sealed record PaymentAttemptsQuery(Guid InvoiceId) : IQuery<IReadOnlyList<PaymentAttemptView>>;

public sealed class PaymentAttemptsQueryHandler(FinancialHistoryService service)
    : IRequestHandler<PaymentAttemptsQuery, IReadOnlyList<PaymentAttemptView>>
{
    public Task<IReadOnlyList<PaymentAttemptView>> Handle(PaymentAttemptsQuery request, CancellationToken cancellationToken) =>
        service.AttemptsAsync(request.InvoiceId, cancellationToken);
}
