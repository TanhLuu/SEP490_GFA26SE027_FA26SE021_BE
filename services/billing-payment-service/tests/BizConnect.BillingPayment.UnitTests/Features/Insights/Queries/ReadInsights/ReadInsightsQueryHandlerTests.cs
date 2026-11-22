using BizConnect.BillingPayment.Application.Features.Insights.Queries.ReadInsightEvidence;
using BizConnect.BillingPayment.Application.Features.Insights.Queries.ReadInsights;
using BizConnect.BillingPayment.Application.Features.Insights;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.UnitTests.Common;
using Xunit;

namespace BizConnect.BillingPayment.UnitTests.Features.Insights.Queries.ReadInsights;
public sealed class ReadInsightsQueryHandlerTests
{
    private readonly Guid _tenant = Guid.NewGuid();

    private sealed class Store(IReadOnlyList<PayoutAccount> rows) : IInsightsStore
    {
        public Task<T> InSnapshotAsync<T>(Func<DateTimeOffset, CancellationToken, Task<T>> work, CancellationToken ct) => work(TestData.T0, ct);
        public Task<int> StatusCountAsync(Guid tenant, InvoiceStatus status, CancellationToken ct) => Task.FromResult(0);
        public Task<decimal?> CollectedAsync(Guid tenant, DateTimeOffset start, DateTimeOffset end, CancellationToken ct) => Task.FromResult<decimal?>(null);
        public Task<InvoiceStatusHistory[]> HistoryAsync(Guid tenant, Guid? after, int size, CancellationToken ct) => Task.FromResult(Array.Empty<InvoiceStatusHistory>());
        public Task<PayoutAccount[]> PayoutReviewsAsync(Guid tenant, Guid? after, int size, CancellationToken ct) =>
            Task.FromResult(rows.Where(a => a.TenantId == tenant && a.SubmittedAt != null && (after == null || a.PayoutAccountId.CompareTo(after.Value) > 0)).OrderBy(a => a.PayoutAccountId).Take(size + 1).ToArray());
    }

    private PayoutAccount Account(PayoutReviewStatus status)
    {
        var account = Make.Account(_tenant, "M", ActiveStatus.INACTIVE);
        account.ReviewStatus = status;
        account.SubmittedBy = Guid.NewGuid();
        account.SubmittedAt = TestData.T0.AddHours(-2);
        if (status is PayoutReviewStatus.APPROVED or PayoutReviewStatus.REJECTED)
            (account.ReviewedBy, account.ReviewedAt) = (Guid.NewGuid(), TestData.T0.AddHours(-1));
        return account;
    }

    private Task<InsightEvidencePage> Read(IReadOnlyList<PayoutAccount> rows, Guid? after = null, int size = 100) =>
        new ReadInsightsQueryHandler(new Store(rows)).Handle(new ReadInsightEvidenceQuery(_tenant, "payout-review", after, size), default);

    [Fact]
    public async Task SubmissionsAndDecisionsReachTheAuditLog()
    {
        var approved = Account(PayoutReviewStatus.APPROVED);
        var rows = new[] { approved, Account(PayoutReviewStatus.REJECTED), Account(PayoutReviewStatus.WITHDRAWN), Account(PayoutReviewStatus.PENDING) };

        var page = await Read(rows);

        Assert.Null(page.Next);
        Assert.Equal(4, page.Items.Count(e => e.Action == "PayoutAccount_SUBMITTED"));
        Assert.Equal(["PayoutAccount_APPROVED", "PayoutAccount_REJECTED", "PayoutAccount_WITHDRAWN"], page.Items.Select(e => e.Action).Where(a => a != "PayoutAccount_SUBMITTED").Order());
        var decision = page.Items.Single(e => e.Action == "PayoutAccount_APPROVED");
        Assert.Equal((approved.ReviewedBy, approved.PayoutAccountId, "billing-payment-service.payout-review.v1"), (decision.ActorId, decision.ResourceId, decision.EventType));
        Assert.Equal(page.Items.Select(e => e.EventId), (await Read(rows)).Items.Select(e => e.EventId));
        Assert.Equal(page.Items.Count, page.Items.Select(e => e.EventId).Distinct().Count());
    }

    [Fact]
    public async Task PagesStayWithinSize()
    {
        var rows = new[] { Account(PayoutReviewStatus.APPROVED), Account(PayoutReviewStatus.APPROVED), Account(PayoutReviewStatus.PENDING) };
        var seen = new HashSet<Guid>();
        Guid? after = null;
        do
        {
            var page = await Read(rows, after, 2);
            Assert.InRange(page.Items.Count, 1, 2);
            foreach (var item in page.Items) seen.Add(item.ResourceId!.Value);
            after = page.Next;
        } while (after is not null);
        Assert.Equal(rows.Select(r => r.PayoutAccountId).ToHashSet(), seen);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(101)]
    public Task PageSizeOutsideOneToHundredIsRejected(int size) => Assert.ThrowsAsync<ArgumentException>(() => Read([], size: size));
}
