namespace BizConnect.BillingPayment.Application.Features.Payments;
public interface IPaymentSynchronizationQueue
{
    Task<IReadOnlyList<Guid>> DueAsync(DateTimeOffset cutoff, DateTimeOffset closedCutoff, int batchSize, CancellationToken ct);
}
