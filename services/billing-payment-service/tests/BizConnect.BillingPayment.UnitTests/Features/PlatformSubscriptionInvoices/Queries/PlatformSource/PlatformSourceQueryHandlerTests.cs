using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Application.Features.Invoices;
using BizConnect.BillingPayment.Application.Features.PlatformSubscriptionInvoices.Queries.PlatformSource;
using BizConnect.BillingPayment.UnitTests.Common;
using Xunit;

namespace BizConnect.BillingPayment.UnitTests.Features.PlatformSubscriptionInvoices.Queries.PlatformSource;

public sealed class PlatformSourceQueryHandlerTests
{
    private readonly PaymentWorld _w = new();

    private Task<InvoiceDetail> Read(Guid subscription, Guid? tenant = null, BillingServiceActor? caller = null) =>
        new PlatformSourceQueryHandler(_w.Details(), _w.Ledger, caller ?? Services.Caller("platform-tenant-service", tenant ?? _w.Tenant, "billing.platform-subscription.read"))
            .Handle(new(subscription, tenant ?? _w.Tenant), default);

    [Fact]
    public async Task ReturnsSubscriptionInvoiceWithHistory()
    {
        var invoice = _w.Ledger.Add(Make.Platform(_w.Tenant));

        var detail = await Read(invoice.SourceId);

        Assert.Equal((invoice.InvoiceId, 2000000m), (detail.Invoice.InvoiceId, detail.Invoice.TotalAmount));
    }

    [Fact]
    public Task InvoiceOfAnotherAssociationIsNotFound()
    {
        var invoice = _w.Ledger.Add(Make.Platform(_w.Tenant));
        return Expect.Failure(() => Read(invoice.SourceId, Guid.NewGuid()), "INVOICE_NOT_FOUND");
    }
}
