using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Application.Features.Invoices.Queries.Get;
using BizConnect.BillingPayment.Application.Features.Invoices.Queries.List;
using BizConnect.BillingPayment.Application.Features.Invoices;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.UnitTests.Common;
using Xunit;

namespace BizConnect.BillingPayment.UnitTests.Features.Invoices.Queries.List;

public sealed class ListQueryHandlerTests
{
    private readonly Guid _tenant = Guid.NewGuid();
    private readonly Guid _company = Guid.NewGuid();
    private readonly Ledger _ledger = new();

    private Task<Page<InvoiceResultV1>> List(BillingIdentity who, InvoiceQuery query) =>
        new ListQueryHandler(_ledger, Who.Actor(who)).Handle(new ListQuery(query), default);

    [Fact]
    public async Task OwnerSeesOnlyOwnInvoices()
    {
        _ledger.Add(Make.Membership(_tenant, _company));
        _ledger.Add(Make.Membership(_tenant, Guid.NewGuid()));

        var page = await List(Who.Owner(_company), new InvoiceQuery { TenantId = _tenant });

        Assert.Equal(_company, _ledger.LastQuery!.PayerId);
        Assert.Single(page.Items);
    }

    [Fact]
    public async Task OwnerSeesTheAssociationsRefundStatement()
    {
        var registration = Guid.NewGuid();
        var invoice = _ledger.Add(Make.EventFee(_tenant, _company, registration, InvoiceStatus.PAID));
        var refunds = new RefundLedger(_ledger);
        refunds.Add(invoice, registration, Guid.NewGuid());

        var page = await new ListQueryHandler(_ledger, Who.Actor(Who.Owner(_company)), refunds).Handle(new ListQuery(new InvoiceQuery { TenantId = _tenant }), default);

        var item = Assert.Single(page.Items);
        Assert.Equal((InvoiceStatus.PAID, 300000m), (item.Status, item.ExternalRefund!.Amount));
    }

    [Fact]
    public Task OwnerCannotReadOtherPayer() =>
        Expect.Failure(() => List(Who.Owner(_company), new InvoiceQuery { TenantId = _tenant, PayerId = Guid.NewGuid() }), "INVOICE_READ_FORBIDDEN");

    [Fact]
    public async Task InvoiceStaffReadOnlyWhatCompaniesPay()
    {
        _ledger.Add(Make.Membership(_tenant, _company));

        var page = await List(Who.InvoiceStaff(_tenant), new InvoiceQuery { TenantId = _tenant });

        Assert.Equal(PayerType.COMPANY, _ledger.LastQuery!.PayerType);
        Assert.Single(page.Items);
    }

    [Fact]
    public Task InvoiceStaffCannotReadThePlatformSubscription() =>
        Expect.Failure(() => List(Who.InvoiceStaff(_tenant), new InvoiceQuery { TenantId = _tenant, PayerType = PayerType.TENANT }), "INVOICE_READ_FORBIDDEN");

    [Fact]
    public Task StaffWithoutTheInvoicePermissionIsRejected() =>
        Expect.Failure(() => List(Who.Custom(_tenant), new InvoiceQuery { TenantId = _tenant }), "INVOICE_READ_FORBIDDEN");

    [Fact]
    public Task InvoiceStaffCannotReadAnotherAssociation() =>
        Expect.Failure(() => List(Who.InvoiceStaff(_tenant), new InvoiceQuery { TenantId = Guid.NewGuid() }), "INVOICE_READ_FORBIDDEN");

    [Fact]
    public Task PageSizeAbove100IsRejected() =>
        Expect.Failure(() => List(Who.Association(_tenant), new InvoiceQuery { TenantId = _tenant, PageSize = 101 }), "INVALID_PAGINATION");
}
