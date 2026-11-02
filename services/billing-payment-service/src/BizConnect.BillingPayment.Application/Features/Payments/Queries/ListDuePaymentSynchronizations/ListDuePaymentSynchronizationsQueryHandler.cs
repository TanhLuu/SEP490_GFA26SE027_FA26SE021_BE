using MediatR;

namespace BizConnect.BillingPayment.Application.Features.Payments.Queries.ListDuePaymentSynchronizations;
public sealed class ListDuePaymentSynchronizationsQueryHandler(IPaymentSynchronizationQueue queue) : IRequestHandler<ListDuePaymentSynchronizationsQuery, IReadOnlyList<Guid>>
{
    public async Task<IReadOnlyList<Guid>> Handle(ListDuePaymentSynchronizationsQuery request, CancellationToken ct) => await queue.DueAsync(request.PendingBefore, request.ClosedBefore, request.Batch, ct);
}
