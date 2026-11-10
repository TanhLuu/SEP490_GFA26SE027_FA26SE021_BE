using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Application.Features.Invoices;
using BizConnect.BillingPayment.Application.Features.Invoices.Queries.Get;
using BizConnect.BillingPayment.Application.Features.Invoices.Queries.List;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.UnitTests.Common;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.BillingPayment.UnitTests.Features.Invoices.Queries;

public sealed class InvoiceQueriesTests
{
    private readonly Guid _tenant = Guid.NewGuid();
    private readonly Guid _company = Guid.NewGuid();
    private readonly Ledger _ledger = new();

    private Task<Page<InvoiceResultV1>> List(BillingIdentity who, InvoiceQuery query) =>
        new ListQueryHandler(_ledger, Who.Actor(who)).Handle(new ListQuery(query), default);

    private Task<InvoiceDetail> Get(BillingIdentity who, Guid id) => new GetQueryHandler(new InvoiceDetailActions(_ledger), _ledger, Who.Actor(who)).Handle(new GetQuery(id, _tenant), default);

    [Fact]
    public async Task SuperAdmin_list_only_returns_platform_subscription_invoices()
    {
        var platform = _ledger.Add(Make.Platform(_tenant));
        _ledger.Add(Make.Membership(_tenant, _company));
        var page = await List(Who.SuperAdmin(), new InvoiceQuery { TenantId = _tenant });
        Assert.Equal(platform.InvoiceId, Assert.Single(page.Items).InvoiceId);
    }

    [Fact]
    public Task SuperAdmin_cannot_request_membership_invoices() =>
        Expect.Failure(() => List(Who.SuperAdmin(), new InvoiceQuery { SourceType = BizConnect.BillingPayment.Domain.Enums.InvoiceSourceType.MEMBERSHIP_FEE }), "INVOICE_READ_FORBIDDEN");

    [Fact]
    public Task SuperAdmin_cannot_open_a_business_invoice_through_the_shared_endpoint() =>
        Expect.Failure(() => Get(Who.SuperAdmin(), _ledger.Add(Make.Membership(_tenant, _company)).InvoiceId), "INVOICE_NOT_FOUND");

    [Fact]
    public async Task SuperAdmin_can_open_a_platform_invoice_through_the_shared_endpoint()
    {
        var invoice = _ledger.Add(Make.Platform(_tenant));
        Assert.Equal(invoice.InvoiceId, (await Get(Who.SuperAdmin(), invoice.InvoiceId)).Invoice.InvoiceId);
    }

    // FN-052-01 Search invoices by scope
    [Fact, UnitCase("FN-052-01", "UTCID05", "N", Pre = "Business owner of C1; one own invoice and one of another company", Input = "list the association's invoices",
        Return = "Search forced to payer C1; 1 invoice")]
    public async Task FN052_01_UTCID05_OwnerSeesOnlyOwnInvoices()
    {
        _ledger.Add(Make.Membership(_tenant, _company));
        _ledger.Add(Make.Membership(_tenant, Guid.NewGuid()));

        var page = await List(Who.Owner(_company), new InvoiceQuery { TenantId = _tenant });

        Assert.Equal(_company, _ledger.LastQuery!.PayerId);
        Assert.Single(page.Items);
    }

    [Fact, UnitCase("FN-052-01", "UTCID06", "A", Pre = "Business owner of C1", Input = "filter by another company as payer", Return = "No data",
        Exception = "BillingException 403 INVOICE_READ_FORBIDDEN")]
    public Task FN052_01_UTCID06_OwnerCannotReadOtherPayer() =>
        Expect.Failure(() => List(Who.Owner(_company), new InvoiceQuery { TenantId = _tenant, PayerId = Guid.NewGuid() }), "INVOICE_READ_FORBIDDEN");

    [Fact, UnitCase("FN-052-01", "UTCID07", "B", Pre = "Association admin", Input = "pageSize = 101", Return = "No data", Exception = "BillingException 400 INVALID_PAGINATION")]
    public Task FN052_01_UTCID07_PageSizeAbove100IsRejected() =>
        Expect.Failure(() => List(Who.Association(_tenant), new InvoiceQuery { TenantId = _tenant, PageSize = 101 }), "INVALID_PAGINATION");

    // FN-052-02 View invoice and transaction details
    [Fact, UnitCase("FN-052-02", "UTCID03", "N", Pre = "Association admin; member invoice with a description", Input = "open invoice", Return = "Detail with a description")]
    public async Task FN052_02_UTCID03_AssociationOpensInvoice()
    {
        var invoice = _ledger.Add(Make.Membership(_tenant, _company));
        invoice.Description = "Membership fee";

        Assert.Equal(invoice.Description, (await Get(Who.Association(_tenant), invoice.InvoiceId)).Invoice.Description);
    }

    [Fact, UnitCase("FN-052-02", "UTCID04", "A", Pre = "Admin of another association", Input = "open T1's invoice", Return = "No data", Exception = "BillingException 403 INVOICE_READ_FORBIDDEN")]
    public Task FN052_02_UTCID04_OtherAssociationIsForbidden() =>
        Expect.Failure(() => Get(Who.Association(Guid.NewGuid()), _ledger.Add(Make.Membership(_tenant, _company)).InvoiceId), "INVOICE_READ_FORBIDDEN");
}
