using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Application.Features.AssociationRevenue;
using BizConnect.BillingPayment.Application.Features.AssociationRevenue.Queries.GetRevenue;
using BizConnect.BillingPayment.UnitTests.Common;
using Xunit;

namespace BizConnect.BillingPayment.UnitTests.Features.AssociationRevenue.Queries.GetRevenue;

public sealed class AssociationRevenueQueryHandlerTests
{
    private sealed class Store : IAssociationRevenueStore
    {
        public (DateTimeOffset Start, DateTimeOffset End, Guid? Tenant, int Page, int Size)? Last;
        public Task<(RevenueTotals Totals, Page<AssociationRevenueRow> Associations)> ReadAsync(DateTimeOffset start, DateTimeOffset end, Guid? tenant, int page, int pageSize, CancellationToken ct)
        {
            Last = (start, end, tenant, page, pageSize);
            return Task.FromResult((new RevenueTotals(1000000m, 200000m, 3), new Page<AssociationRevenueRow>([], page, pageSize, 0)));
        }
    }

    private readonly Store _store = new();

    private Task<AssociationRevenueReport> Read(AssociationRevenueQuery query, BillingIdentity? who = null) =>
        new AssociationRevenueQueryHandler(Who.Actor(who ?? Who.SuperAdmin()), _store, new FixedClock()).Handle(query, default);

    [Fact]
    public async Task DefaultsToCurrentVietnamMonth()
    {
        var report = await Read(new());

        Assert.Equal((new DateOnly(2026, 10, 1), new DateOnly(2026, 10, 31)), (report.FromDate, report.ToDate));
        Assert.Equal(new DateTimeOffset(2026, 10, 1, 0, 0, 0, TimeSpan.FromHours(7)).ToUniversalTime(), _store.Last!.Value.Start);
        Assert.Equal(1000000m, report.Totals.MembershipRevenue);
    }

    [Fact]
    public async Task ChosenPeriodAndAssociationReachTheStore()
    {
        var tenant = Guid.NewGuid();

        await Read(new(new DateOnly(2026, 1, 1), new DateOnly(2026, 3, 31), tenant, 2, 50));

        Assert.Equal((tenant, 2, 50), (_store.Last!.Value.Tenant, _store.Last.Value.Page, _store.Last.Value.Size));
        Assert.Equal(new DateTimeOffset(2026, 4, 1, 0, 0, 0, TimeSpan.FromHours(7)).ToUniversalTime(), _store.Last.Value.End);
    }
}
