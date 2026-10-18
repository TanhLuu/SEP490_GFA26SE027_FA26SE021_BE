using BizConnect.BillingPayment.Application.Configuration;
using BizConnect.BillingPayment.Application.Invoices;
using Xunit;

namespace BizConnect.BillingPayment.UnitTests;

public sealed class AssociationRevenueTests
{
    [Theory]
    [InlineData("ASSOCIATION_ADMIN", "SYSTEM", "TENANT")]
    [InlineData("BUSINESS_OWNER", "SYSTEM", "COMPANY")]
    [InlineData("SUPER_ADMIN", "CUSTOM", "PLATFORM")]
    public async Task NonPlatformAdminsCannotReadRevenue(string role, string kind, string scope)
    {
        var actor = new BillingActor(); actor.SetVerifiedIdentity(new(Guid.NewGuid(), role, kind, scope, scope == "PLATFORM" ? null : Guid.NewGuid()));
        var store = new Store();
        var error = await Assert.ThrowsAsync<BillingException>(() => new AssociationRevenueHandler(actor, store, new Clock()).Handle(new(), default));
        Assert.Equal("REVENUE_REPORT_FORBIDDEN", error.Code); Assert.False(store.Called);
    }
    [Fact]
    public async Task ReportUsesVietnamPaymentDaysAndPreservesStoreTotalsAcrossPages()
    {
        var actor = new BillingActor(); actor.SetVerifiedIdentity(new(Guid.NewGuid(), "SUPER_ADMIN", "SYSTEM", "PLATFORM", null));
        var store = new Store(); var handler = new AssociationRevenueHandler(actor, store, new Clock());
        var result = await handler.Handle(new(new(2026, 10, 1), new(2026, 10, 18), Page: 2, PageSize: 1), default);
        Assert.Equal(new DateTimeOffset(2026, 9, 30, 17, 0, 0, TimeSpan.Zero), store.Start);
        Assert.Equal(new DateTimeOffset(2026, 10, 18, 17, 0, 0, TimeSpan.Zero), store.End);
        Assert.Equal(300000, result.Totals.TotalRevenue); Assert.Equal(2, result.Associations.PageNumber);
        Assert.Equal(1, result.Associations.PageSize); Assert.Empty(result.Associations.Items);
        var defaults = await handler.Handle(new(), default);
        Assert.Equal(new DateOnly(2026, 10, 1), defaults.FromDate); Assert.Equal(new DateOnly(2026, 10, 18), defaults.ToDate);
    }
    [Fact]
    public void InvalidAndOverflowingPeriodsAreRejected()
    {
        foreach (var range in new[] { (new DateOnly(2026, 10, 18), new DateOnly(2026, 10, 1)), (DateOnly.MinValue, DateOnly.MinValue), (new DateOnly(2026, 1, 1), DateOnly.MaxValue) })
            Assert.Equal("INVALID_REVENUE_PERIOD", Assert.Throws<BillingException>(() => RevenuePeriod.Range(range.Item1, range.Item2)).Code);
    }
    private sealed class Clock : TimeProvider { public override DateTimeOffset GetUtcNow() => new(2026, 10, 17, 20, 0, 0, TimeSpan.Zero); }
    private sealed class Store : IAssociationRevenueStore
    {
        public bool Called; public DateTimeOffset Start, End;
        public Task<(RevenueTotals Totals, Page<AssociationRevenueRow> Associations)> ReadAsync(DateTimeOffset start, DateTimeOffset end, Guid? tenant, int page, int pageSize, CancellationToken ct)
        {
            Called = true; Start = start; End = end;
            return Task.FromResult((new RevenueTotals(100000, 200000, 5), new Page<AssociationRevenueRow>([], page, pageSize, 2)));
        }
    }
}
