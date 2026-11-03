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
    [Fact, UnitCase("FN-052-02", "UTCID01", "N", Pre = "Super admin; unpaid invoice 500,000 in workspace", Input = "open invoice detail", Return = "Remaining amount 500,000")]
    public async Task FN052_02_UTCID01_ShowsInvoiceDetail()
    {
        var invoice = Make.Membership(Guid.NewGuid(), Guid.NewGuid());
        _store.Details[invoice.InvoiceId] = new FinanceInvoiceDetail(new InvoiceDetail(InvoiceUseCaseRules.View(invoice), [], []), invoice.CreatedAt,
            FinanceWorkspaceRules.Remaining(invoice), false, new Page<FinanceAttemptView>([], 1, 20, 0), new Page<FinanceTransactionView>([], 1, 20, 0), []);

        var detail = await new FinanceWorkspaceDetailQueryHandler(Who.Actor(Who.SuperAdmin()), _store).Handle(new FinanceWorkspaceDetailQuery(invoice.InvoiceId, 1, 1, 20), default);

        Assert.Equal(500000m, detail.RemainingAmount);
    }

    [Fact, UnitCase("FN-052-02", "UTCID02", "A", Pre = "Super admin", Input = "unknown invoice id", Return = "No data", Exception = "BillingException 404 INVOICE_NOT_FOUND")]
    public Task FN052_02_UTCID02_UnknownInvoice() => Expect.Failure(
        () => new FinanceWorkspaceDetailQueryHandler(Who.Actor(Who.SuperAdmin()), _store).Handle(new FinanceWorkspaceDetailQuery(Guid.NewGuid(), 1, 1, 20), default),
        "INVOICE_NOT_FOUND");
}
