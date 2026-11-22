using MediatR;

namespace BizConnect.BillingPayment.Application.Features.Receipts.Queries.ListMissingReceipts;
public sealed class ListMissingReceiptsQueryHandler(IAutomaticReceiptStore store) : IRequestHandler<ListMissingReceiptsQuery, AutomaticReceiptCandidate[]>
{
    public Task<AutomaticReceiptCandidate[]> Handle(ListMissingReceiptsQuery request, CancellationToken ct) => store.CandidatesAsync(request.Skip, ct);
}
