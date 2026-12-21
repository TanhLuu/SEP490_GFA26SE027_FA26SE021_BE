using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Application.Features.Invoices;
using BizConnect.BillingPayment.Application.Features.Invoices.Queries.Get;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.UnitTests.Common;
using Xunit;

namespace BizConnect.BillingPayment.UnitTests.Features.Invoices.Queries.Get;

/// <summary>
/// An invoice is read only inside its association. The Super Admin sees only what associations pay the platform,
/// and association staff see only what companies pay the association.
/// </summary>
[Trait("Scope", "Core")]
public sealed class GetQueryHandlerTests
{
    private readonly PaymentWorld _w = new();

    private Task<InvoiceDetail> Get(Guid id, Guid? tenant, BillingIdentity? who) =>
        new GetQueryHandler(_w.Details(), _w.Ledger, Who.Actor(who)).Handle(new(id, tenant), default);

    [Trait("Type", "N")]
    [Fact]
    public async Task AssociationReadsOwnInvoiceWithHistory()
    {
        var invoice = _w.MemberInvoice();
        _w.Ledger.AddHistory(new() { InvoiceStatusHistoryId = Guid.NewGuid(), InvoiceId = invoice.InvoiceId, FromStatus = InvoiceStatus.DRAFT, ToStatus = InvoiceStatus.ISSUED, ChangedByType = ActorType.SYSTEM, ChangedAt = TestData.T0 });

        var detail = await Get(invoice.InvoiceId, null, Who.Association(_w.Tenant));

        Assert.Equal(invoice.InvoiceId, detail.Invoice.InvoiceId);
        Assert.Equal(InvoiceStatus.ISSUED, Assert.Single(detail.History).ToStatus);
    }

    [Trait("Type", "A")]
    [Fact]
    public Task AdminCannotAskForAnotherAssociation() =>
        Expect.Failure(() => Get(_w.MemberInvoice().InvoiceId, _w.Tenant, Who.Association(Guid.NewGuid())), "INVOICE_READ_FORBIDDEN");

    [Trait("Type", "N")]
    [Fact]
    public async Task SuperAdminReadsPlatformInvoice()
    {
        var invoice = _w.Ledger.Add(Make.Platform(_w.Tenant));

        var detail = await Get(invoice.InvoiceId, _w.Tenant, Who.SuperAdmin());

        Assert.Equal((invoice.InvoiceId, PayeeType.PLATFORM), (detail.Invoice.InvoiceId, detail.Invoice.PayeeType));
    }

    [Trait("Type", "A")]
    [Fact]
    public Task InvoiceStaffDoNotSeeThePlatformSubscription() =>
        Expect.Failure(() => Get(_w.Ledger.Add(Make.Platform(_w.Tenant)).InvoiceId, null, Who.InvoiceStaff(_w.Tenant)), "INVOICE_NOT_FOUND");
}
