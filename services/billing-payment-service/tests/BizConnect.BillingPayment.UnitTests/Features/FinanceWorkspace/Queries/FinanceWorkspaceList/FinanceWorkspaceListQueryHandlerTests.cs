using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Application.Features.FinanceWorkspace.Queries.FinanceWorkspaceDetail;
using BizConnect.BillingPayment.Application.Features.FinanceWorkspace.Queries.FinanceWorkspaceList;
using BizConnect.BillingPayment.Application.Features.FinanceWorkspace;
using BizConnect.BillingPayment.Application.Features.Invoices;
using BizConnect.BillingPayment.UnitTests.Common;
using Xunit;

namespace BizConnect.BillingPayment.UnitTests.Features.FinanceWorkspace.Queries.FinanceWorkspaceList;

public sealed class FinanceWorkspaceListQueryHandlerTests
{
    private readonly FinanceStore _store = new();
    private sealed class Tenants : IFinanceTenantLookup
    {
        public IReadOnlyList<Guid> Matches = [];
        public int Calls;
        public Task<IReadOnlyList<Guid>> SearchAsync(string search, CancellationToken ct) { Calls++; return Task.FromResult(Matches); }
    }
    private readonly Tenants _tenants = new();

    private Task<FinanceInvoicePage> List(FinanceInvoiceQuery query, BillingIdentity? who = null) =>
        new FinanceWorkspaceListQueryHandler(Who.Actor(who ?? Who.SuperAdmin()), _store, _tenants).Handle(new FinanceWorkspaceListQuery(query), default);

    [Fact]
    public async Task ServerAssociationMatchesAreUnionedWithoutClientLimitAndLookupFollowsAuthorization()
    {
        _tenants.Matches = Enumerable.Range(0, 101).Select(_ => Guid.NewGuid()).ToArray();
        await List(new FinanceInvoiceQuery { Search = "Hiệp hội", Page = 2 });
        Assert.Equal(101, _store.LastFilter!.SearchTenantIds!.Count);
        Assert.Equal(2, _store.LastFilter.Page);
        Assert.Equal(1, _tenants.Calls);
        await Assert.ThrowsAsync<BillingException>(() => List(new FinanceInvoiceQuery { Search = "name" }, Who.Owner(Guid.NewGuid())));
        Assert.Equal(1, _tenants.Calls);
    }

    [Fact]
    public async Task AssociationSearchIdsAreDeduplicated()
    {
        var a = Guid.NewGuid();
        var b = Guid.NewGuid();
        await List(new FinanceInvoiceQuery { Search = "  Hòa Bình  ", SearchTenantIds = $"{a},{b},{a}", Status = BizConnect.BillingPayment.Domain.Enums.InvoiceStatus.PAID, Page = 2 });
        Assert.Equal("Hòa Bình", _store.LastFilter!.Search);
        Assert.Equal(new[] { a, b }, _store.LastFilter.SearchTenantIds);
        Assert.Equal(2, _store.LastFilter.Page);
        Assert.Equal(BizConnect.BillingPayment.Domain.Enums.InvoiceStatus.PAID, _store.LastFilter.Status);
    }
}
