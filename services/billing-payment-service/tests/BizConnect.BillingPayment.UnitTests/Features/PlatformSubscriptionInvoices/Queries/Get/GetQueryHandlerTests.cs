using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Application.Features.Invoices;
using BizConnect.BillingPayment.Application.Features.PlatformSubscriptionInvoices.Queries.Get;
using BizConnect.BillingPayment.UnitTests.Common;
using Xunit;

namespace BizConnect.BillingPayment.UnitTests.Features.PlatformSubscriptionInvoices.Queries.Get;

public sealed class GetQueryHandlerTests
{
    private readonly PaymentWorld _w = new();

    private Task<InvoiceDetail> Get(Guid subscription, BillingServiceActor? caller = null) =>
        new GetQueryHandler(_w.Details(), _w.Ledger, caller ?? Services.Caller("platform-tenant-service", _w.Tenant, "billing.platform-subscription.read"))
            .Handle(new(subscription, _w.Tenant), default);

    [Fact]
    public async Task ReturnsInvoiceOfSubscription()
    {
        var invoice = _w.Ledger.Add(Make.Platform(_w.Tenant));

        Assert.Equal(invoice.InvoiceId, (await Get(invoice.SourceId)).Invoice.InvoiceId);
    }

    [Fact]
    public Task SubscriptionWithoutInvoiceIsNotFound() => Expect.Failure(() => Get(Guid.NewGuid()), "INVOICE_NOT_FOUND");
}
