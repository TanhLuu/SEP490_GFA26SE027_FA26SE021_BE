using MediatR;

namespace BizConnect.BillingPayment.Application.Features.Payments.Queries.ListDuePaymentSynchronizations;
public sealed record ListDuePaymentSynchronizationsQuery(DateTimeOffset PendingBefore, DateTimeOffset ClosedBefore, int Batch) : IRequest<IReadOnlyList<Guid>>;
