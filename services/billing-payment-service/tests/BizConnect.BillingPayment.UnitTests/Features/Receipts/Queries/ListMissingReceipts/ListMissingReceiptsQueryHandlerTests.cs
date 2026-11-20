using BizConnect.BillingPayment.Application.Features.Receipts;
using BizConnect.BillingPayment.Application.Features.Receipts.Queries.ListMissingReceipts;
using Xunit;

namespace BizConnect.BillingPayment.UnitTests.Features.Receipts.Queries.ListMissingReceipts;

public sealed class ListMissingReceiptsQueryHandlerTests
{
    private sealed class Store(AutomaticReceiptCandidate[] candidates) : IAutomaticReceiptStore
    {
        public Guid[]? Skipped;
        public Task<AutomaticReceiptCandidate[]> CandidatesAsync(Guid[] skip, CancellationToken ct)
        {
            Skipped = skip;
            return Task.FromResult(candidates.Where(c => !skip.Contains(c.Invoice)).ToArray());
        }
    }

    [Fact]
    public async Task SkippedInvoicesAreLeftOut()
    {
        var (kept, skipped) = (new AutomaticReceiptCandidate(Guid.NewGuid(), Guid.NewGuid()), new AutomaticReceiptCandidate(Guid.NewGuid(), Guid.NewGuid()));
        var store = new Store([kept, skipped]);

        var result = await new ListMissingReceiptsQueryHandler(store).Handle(new([skipped.Invoice]), default);

        Assert.Equal(kept, Assert.Single(result));
        Assert.NotNull(store.Skipped);
        Assert.Equal([skipped.Invoice], store.Skipped!);
    }
}
