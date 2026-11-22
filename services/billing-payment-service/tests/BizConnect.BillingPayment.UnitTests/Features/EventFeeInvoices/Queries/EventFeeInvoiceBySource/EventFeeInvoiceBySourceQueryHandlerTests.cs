using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Application.Features.EventFeeInvoices.Queries.EventFeeInvoiceBySource;
using BizConnect.BillingPayment.Application.Features.Invoices;
using BizConnect.BillingPayment.UnitTests.Common;
using Xunit;

namespace BizConnect.BillingPayment.UnitTests.Features.EventFeeInvoices.Queries.EventFeeInvoiceBySource;

public sealed class EventFeeInvoiceBySourceQueryHandlerTests
{
    private readonly Guid _tenant = Guid.NewGuid();
    private readonly Guid _registration = Guid.NewGuid();
    private readonly Ledger _ledger = new();

    private Task<InvoiceResultV1> Read(Guid registration, BillingServiceActor? caller = null) =>
        new EventFeeInvoiceBySourceQueryHandler(_ledger, caller ?? Services.Caller("community-event-service", _tenant, "billing.event-fee.read"))
            .Handle(new(registration, _tenant), default);

    [Fact]
    public async Task ReturnsRegistrationInvoice()
    {
        var invoice = _ledger.Add(Make.EventFee(_tenant, Guid.NewGuid(), _registration));

        var view = await Read(_registration);

        Assert.Equal((invoice.InvoiceId, 300000m), (view.InvoiceId, view.TotalAmount));
    }

    [Fact]
    public Task RegistrationWithoutInvoiceIsNotFound() => Expect.Failure(() => Read(_registration), "INVOICE_NOT_FOUND");
}
