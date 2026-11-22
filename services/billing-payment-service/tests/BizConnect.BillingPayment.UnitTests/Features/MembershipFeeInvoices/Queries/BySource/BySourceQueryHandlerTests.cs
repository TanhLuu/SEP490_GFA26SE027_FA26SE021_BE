using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Application.Features.Invoices;
using BizConnect.BillingPayment.Application.Features.MembershipFeeInvoices.Queries.BySource;
using BizConnect.BillingPayment.UnitTests.Common;
using Xunit;

namespace BizConnect.BillingPayment.UnitTests.Features.MembershipFeeInvoices.Queries.BySource;

public sealed class BySourceQueryHandlerTests
{
    private readonly PaymentWorld _w = new();

    private Task<InvoiceDetail> Read(Guid source, BillingServiceActor? caller = null) =>
        new BySourceQueryHandler(_w.Details(), _w.Ledger, caller ?? Services.Caller("company-membership-service", _w.Tenant, "billing.membership-fee.read"))
            .Handle(new(source, _w.Tenant), default);

    [Fact]
    public async Task ReturnsInvoiceOfMembershipRequest()
    {
        var invoice = _w.MemberInvoice();

        Assert.Equal(invoice.InvoiceId, (await Read(invoice.SourceId)).Invoice.InvoiceId);
    }

    [Fact]
    public Task RequestWithoutInvoiceIsNotFound() => Expect.Failure(() => Read(Guid.NewGuid()), "INVOICE_NOT_FOUND");
}
