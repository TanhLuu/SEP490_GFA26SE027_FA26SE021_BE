using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Application.Features.FinanceWorkspace;
using BizConnect.BillingPayment.Application.Features.FinanceWorkspace.Queries.FinanceWorkspaceDetail;
using BizConnect.BillingPayment.Application.Features.FinanceWorkspace.Queries.FinanceWorkspaceList;
using BizConnect.BillingPayment.Application.Features.Invoices;
using BizConnect.BillingPayment.UnitTests.Common;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.BillingPayment.UnitTests.Features.FinanceWorkspace.Queries;

public sealed class FinanceWorkspaceTests
{
    private readonly FinanceStore _store = new();

    private Task<FinanceInvoicePage> List(FinanceInvoiceQuery query, BillingIdentity? who = null) =>
        new FinanceWorkspaceListQueryHandler(Who.Actor(who ?? Who.SuperAdmin()), _store).Handle(new FinanceWorkspaceListQuery(query), default);

    [Fact, UnitCase("FN-052-01", "UTCID02", "N", Pre = "SA; association name resolved to duplicate tenant IDs", Input = "Search name, associations, PAID status and page 2", Return = "Canonical search, distinct associations, status and page preserved", Exception = "None", Log = "None")]
    public async Task FN052_01_UTCID02_AssociationSearchIdsAreDeduplicated()
    {
        var a = Guid.NewGuid();
        var b = Guid.NewGuid();
        await List(new FinanceInvoiceQuery { Search = "  Hòa Bình  ", SearchTenantIds = $"{a},{b},{a}", Status = BizConnect.BillingPayment.Domain.Enums.InvoiceStatus.PAID, Page = 2 });
        Assert.Equal("Hòa Bình", _store.LastFilter!.Search);
        Assert.Equal(new[] { a, b }, _store.LastFilter.SearchTenantIds);
        Assert.Equal(2, _store.LastFilter.Page);
        Assert.Equal(BizConnect.BillingPayment.Domain.Enums.InvoiceStatus.PAID, _store.LastFilter.Status);
    }

    [Fact, UnitCase("FN-052-01", "UTCID04", "B", Pre = "Super admin", Input = "period of 365 days", Return = "List returned")]
    public async Task FN052_01_UTCID04_YearLongPeriodIsAllowed()
    {
        await List(new FinanceInvoiceQuery { FromDate = new(2025, 10, 31), ToDate = new(2026, 10, 31) });
        Assert.NotNull(_store.LastFilter);
    }

    [Fact, UnitCase("FN-052-01", "UTCID05", "B", Pre = "Super admin", Input = "period of 366 days", Return = "No data", Exception = "BillingException 400 INVALID_FINANCE_PERIOD")]
    public Task FN052_01_UTCID05_LongerPeriodIsRejected() =>
        Expect.Failure(() => List(new FinanceInvoiceQuery { FromDate = new(2025, 10, 30), ToDate = new(2026, 10, 31) }), "INVALID_FINANCE_PERIOD");

}
