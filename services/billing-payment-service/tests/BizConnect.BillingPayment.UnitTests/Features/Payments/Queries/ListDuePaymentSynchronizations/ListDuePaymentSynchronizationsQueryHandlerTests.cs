using BizConnect.BillingPayment.Application.Features.Payments;
using BizConnect.BillingPayment.Application.Features.Payments.Queries.ListDuePaymentSynchronizations;
using BizConnect.BillingPayment.UnitTests.Common;
using Xunit;

namespace BizConnect.BillingPayment.UnitTests.Features.Payments.Queries.ListDuePaymentSynchronizations;

public sealed class ListDuePaymentSynchronizationsQueryHandlerTests
{
    private sealed class Queue(IReadOnlyList<Guid> due) : IPaymentSynchronizationQueue
    {
        public (DateTimeOffset Pending, DateTimeOffset Closed, int Batch)? Asked;
        public Task<IReadOnlyList<Guid>> DueAsync(DateTimeOffset cutoff, DateTimeOffset closedCutoff, int batchSize, CancellationToken ct)
        {
            Asked = (cutoff, closedCutoff, batchSize);
            return Task.FromResult(due);
        }
    }

    [Fact]
    public async Task ReturnsDueCheckoutsForTheGivenCutoffs()
    {
        var queue = new Queue([Guid.NewGuid(), Guid.NewGuid()]);
        var (pending, closed) = (TestData.T0.AddMinutes(-5), TestData.T0.AddHours(-1));

        var due = await new ListDuePaymentSynchronizationsQueryHandler(queue).Handle(new(pending, closed, 50), default);

        Assert.Equal(2, due.Count);
        Assert.Equal((pending, closed, 50), queue.Asked);
    }
}
