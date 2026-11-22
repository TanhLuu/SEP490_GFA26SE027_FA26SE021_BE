using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Application.Features.AssociationBillingOverview;
using BizConnect.BillingPayment.Application.Features.AssociationBillingOverview.Queries.GetOverview;
using BizConnect.BillingPayment.UnitTests.Common;
using Xunit;

namespace BizConnect.BillingPayment.UnitTests.Features.AssociationBillingOverview.Queries.GetOverview;

public sealed class AssociationBillingOverviewQueryHandlerTests
{
    private sealed class Store : IAssociationBillingOverviewStore
    {
        public AssociationBillingTotals? Totals;
        public MonthlyCollection[] Collections = [];
        public (DateTimeOffset Start, DateTimeOffset End)? Window;
        public Task<AssociationBillingTotals?> TotalsAsync(Guid tenantId, DateTimeOffset now, CancellationToken ct) => Task.FromResult(Totals);
        public Task<MonthlyCollection[]> CollectionsAsync(Guid tenantId, DateTimeOffset now, DateTimeOffset start, DateTimeOffset end, CancellationToken ct)
        {
            Window = (start, end);
            return Task.FromResult(Collections);
        }
    }

    private readonly Guid _tenant = Guid.NewGuid();
    private readonly Store _store = new();

    private Task<Application.Features.AssociationBillingOverview.AssociationBillingOverview> Read(BillingIdentity? who = null) =>
        new AssociationBillingOverviewQueryHandler(Who.Actor(who ?? Who.Association(_tenant)), _store, new FixedClock()).Handle(new(_tenant), default);

    [Fact]
    public async Task ShowsTotalsAndSixMonthsOfCollections()
    {
        _store.Totals = new(10, 6, 2, 3000000m);
        _store.Collections = [new(2026, 10, 1500000m), new(2026, 7, 500000m)];

        var overview = await Read();

        Assert.Equal((10, 6, 2, 3000000m, TestData.T0), (overview.InvoiceCount, overview.PaidCount, overview.OverdueCount, overview.CollectedAmount, overview.EvaluatedAt));
        Assert.Equal([5, 6, 7, 8, 9, 10], overview.Months.Select(m => m.Month));
        Assert.Equal([0m, 0m, 500000m, 0m, 0m, 1500000m], overview.Months.Select(m => m.Amount));
    }

    [Fact]
    public async Task WindowStartsOnFirstVietnamDayFiveMonthsAgo()
    {
        await Read();

        var start = new DateTimeOffset(2026, 5, 1, 0, 0, 0, TimeSpan.FromHours(7));
        Assert.Equal((start.ToUniversalTime(), start.AddMonths(6).ToUniversalTime()), _store.Window);
    }
}
