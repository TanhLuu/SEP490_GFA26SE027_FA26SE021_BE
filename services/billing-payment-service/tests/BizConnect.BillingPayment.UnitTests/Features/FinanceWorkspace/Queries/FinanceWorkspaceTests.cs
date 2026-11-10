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

    [Fact]
    public async Task Association_search_ids_are_deduplicated_and_preserve_the_text_search()
    {
        var a = Guid.NewGuid();
        var b = Guid.NewGuid();
        await List(new FinanceInvoiceQuery { Search = "  Hòa Bình  ", SearchTenantIds = $"{a},{b},{a}", Status = BizConnect.BillingPayment.Domain.Enums.InvoiceStatus.PAID, Page = 2 });
        Assert.Equal("Hòa Bình", _store.LastFilter!.Search);
        Assert.Equal(new[] { a, b }, _store.LastFilter.SearchTenantIds);
        Assert.Equal(2, _store.LastFilter.Page);
        Assert.Equal(BizConnect.BillingPayment.Domain.Enums.InvoiceStatus.PAID, _store.LastFilter.Status);
    }

    [Theory]
    [InlineData("not-a-guid")]
    [InlineData("00000000-0000-0000-0000-000000000000")]
    [InlineData("00000000-0000-0000-0000-000000000001,")]
    public Task Malformed_association_search_ids_are_rejected(string ids) =>
        Expect.Failure(() => List(new FinanceInvoiceQuery { Search = "name", SearchTenantIds = ids }), "INVALID_FINANCE_FILTER");

    [Fact]
    public Task Association_search_ids_require_text() => Expect.Failure(
        () => List(new FinanceInvoiceQuery { SearchTenantIds = Guid.NewGuid().ToString() }), "INVALID_FINANCE_FILTER");

    [Fact]
    public Task Association_search_ids_are_bounded() => Expect.Failure(
        () => List(new FinanceInvoiceQuery { Search = "name", SearchTenantIds = string.Join(',', Enumerable.Range(0, 101).Select(_ => Guid.NewGuid())) }), "INVALID_FINANCE_FILTER");

    // FN-052-01 Search invoices by scope
    [Fact, UnitCase("FN-052-01", "UTCID01", "N", Pre = "Super admin", Input = "fromDate=2026-10-01; toDate=2026-10-31 (Vietnam dates)",
        Return = "Searched from 2026-09-30T17:00Z to 2026-10-31T17:00Z")]
    public async Task FN052_01_UTCID01_VietnamDatesBecomeUtcRange()
    {
        await List(new FinanceInvoiceQuery { FromDate = new(2026, 10, 1), ToDate = new(2026, 10, 31) });

        Assert.Equal(new DateTimeOffset(2026, 9, 30, 17, 0, 0, TimeSpan.Zero), _store.LastFilter!.From);
        Assert.Equal(new DateTimeOffset(2026, 10, 31, 17, 0, 0, TimeSpan.Zero), _store.LastFilter.To);
    }

    [Fact, UnitCase("FN-052-01", "UTCID02", "A", Pre = "Association admin", Input = "open platform finance workspace", Return = "No data",
        Exception = "BillingException 403 PLATFORM_FINANCE_FORBIDDEN")]
    public Task FN052_01_UTCID02_AssociationCannotOpenPlatformFinance() =>
        Expect.Failure(() => List(new FinanceInvoiceQuery(), Who.Association(Guid.NewGuid())), "PLATFORM_FINANCE_FORBIDDEN");

    [Fact, UnitCase("FN-052-01", "UTCID03", "B", Pre = "Super admin", Input = "period of 365 days", Return = "List returned")]
    public async Task FN052_01_UTCID03_YearLongPeriodIsAllowed()
    {
        await List(new FinanceInvoiceQuery { FromDate = new(2025, 10, 31), ToDate = new(2026, 10, 31) });
        Assert.NotNull(_store.LastFilter);
    }

    [Fact, UnitCase("FN-052-01", "UTCID04", "B", Pre = "Super admin", Input = "period of 366 days", Return = "No data", Exception = "BillingException 400 INVALID_FINANCE_PERIOD")]
    public Task FN052_01_UTCID04_LongerPeriodIsRejected() =>
        Expect.Failure(() => List(new FinanceInvoiceQuery { FromDate = new(2025, 10, 30), ToDate = new(2026, 10, 31) }), "INVALID_FINANCE_PERIOD");

    // FN-052-02 View invoice and transaction details
    [Fact, UnitCase("FN-052-02", "UTCID01", "N", Pre = "Super admin; unpaid platform invoice 2,000,000", Input = "open invoice detail", Return = "Invoice of 2,000,000 with its history; cancel offered")]
    public async Task FN052_02_UTCID01_ShowsInvoiceDetail()
    {
        var invoice = Make.Platform(Guid.NewGuid());
        _store.Details[invoice.InvoiceId] = new FinanceInvoiceDetail(new InvoiceDetail(InvoiceUseCaseRules.View(invoice), []), FinanceWorkspaceRules.CanCancel(invoice));

        var detail = await new FinanceWorkspaceDetailQueryHandler(Who.Actor(Who.SuperAdmin()), _store).Handle(new FinanceWorkspaceDetailQuery(invoice.InvoiceId), default);

        Assert.Equal(2000000m, detail.Invoice.Invoice.TotalAmount);
        Assert.True(detail.CanCancel);
    }

    [Fact, UnitCase("FN-052-02", "UTCID02", "A", Pre = "Super admin", Input = "unknown invoice id", Return = "No data", Exception = "BillingException 404 INVOICE_NOT_FOUND")]
    public Task FN052_02_UTCID02_UnknownInvoice() => Expect.Failure(
        () => new FinanceWorkspaceDetailQueryHandler(Who.Actor(Who.SuperAdmin()), _store).Handle(new FinanceWorkspaceDetailQuery(Guid.NewGuid()), default),
        "INVOICE_NOT_FOUND");

    [Fact, UnitCase("FN-052-02", "UTCID07", "A", Pre = "Super admin; business membership invoice to an association", Input = "open invoice detail", Return = "No data",
        Exception = "BillingException 404 INVOICE_NOT_FOUND")]
    public Task FN052_02_UTCID07_BusinessInvoiceIsNotInPlatformWorkspace()
    {
        var invoice = Make.Membership(Guid.NewGuid(), Guid.NewGuid());
        _store.Details[invoice.InvoiceId] = new FinanceInvoiceDetail(new InvoiceDetail(InvoiceUseCaseRules.View(invoice), []), false);
        return Expect.Failure(
            () => new FinanceWorkspaceDetailQueryHandler(Who.Actor(Who.SuperAdmin()), _store).Handle(new FinanceWorkspaceDetailQuery(invoice.InvoiceId), default),
            "INVOICE_NOT_FOUND");
    }
}
