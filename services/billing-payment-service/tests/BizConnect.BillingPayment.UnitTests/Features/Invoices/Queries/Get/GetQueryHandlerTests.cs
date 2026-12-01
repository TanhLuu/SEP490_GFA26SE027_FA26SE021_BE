using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Application.Features.Invoices;
using BizConnect.BillingPayment.Application.Features.Invoices.Queries.Get;
using BizConnect.BillingPayment.UnitTests.Common;
using Xunit;

namespace BizConnect.BillingPayment.UnitTests.Features.Invoices.Queries.Get;

public sealed class GetQueryHandlerTests
{
    private readonly PaymentWorld _w = new();

    private Task<InvoiceDetail> Get(Guid id, Guid? tenant, BillingIdentity? who) =>
        new GetQueryHandler(_w.Details(), _w.Ledger, Who.Actor(who)).Handle(new(id, tenant), default);

    [Fact]
    public async Task AssociationReadsOwnInvoice()
    {
        var invoice = _w.MemberInvoice();

        var detail = await Get(invoice.InvoiceId, null, Who.Association(_w.Tenant));

        Assert.Equal(invoice.InvoiceId, detail.Invoice.InvoiceId);
    }

    [Fact]
    public async Task InvoiceStaffReadMemberInvoiceButNotThePlatformSubscription()
    {
        var member = _w.MemberInvoice();
        var platform = _w.Ledger.Add(Make.Platform(_w.Tenant));

        Assert.Equal(member.InvoiceId, (await Get(member.InvoiceId, null, Who.InvoiceStaff(_w.Tenant))).Invoice.InvoiceId);
        await Expect.Failure(() => Get(platform.InvoiceId, null, Who.InvoiceStaff(_w.Tenant)), "INVOICE_NOT_FOUND");
        await Expect.Failure(() => Get(member.InvoiceId, null, Who.Custom(_w.Tenant)), "INVOICE_READ_FORBIDDEN");
    }

    [Fact]
    public async Task SuperAdminReadsPlatformInvoice()
    {
        var invoice = _w.Ledger.Add(Make.Platform(_w.Tenant));

        Assert.Equal(invoice.InvoiceId, (await Get(invoice.InvoiceId, _w.Tenant, Who.SuperAdmin())).Invoice.InvoiceId);
    }
}
