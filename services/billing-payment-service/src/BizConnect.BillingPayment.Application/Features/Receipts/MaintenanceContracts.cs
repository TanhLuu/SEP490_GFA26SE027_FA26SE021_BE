namespace BizConnect.BillingPayment.Application.Features.Receipts;
public sealed record AutomaticReceiptCandidate(Guid Invoice, Guid Transaction);
public interface IAutomaticReceiptStore
{
    Task<AutomaticReceiptCandidate[]> CandidatesAsync(Guid[] skip, CancellationToken ct);
}
