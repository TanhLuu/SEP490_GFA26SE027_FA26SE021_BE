using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Application.Features.Payments.Commands.PaymentSynchronizeKnown;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.UnitTests.Common;
using Xunit;

namespace BizConnect.BillingPayment.UnitTests.Features.Payments.Commands.PaymentSynchronizeKnown;

public sealed class PaymentSynchronizeKnownCommandHandlerTests
{
    private readonly PaymentWorld _w = new();

    private Task Synchronize(Guid intent) =>
        new PaymentSynchronizeKnownCommandHandler(_w.Settlement(), _w.Ledger, _w.Clock).Handle(new(intent), default);

    [Fact]
    public async Task PaidCheckoutIsSettled()
    {
        var (invoice, intent) = _w.PlatformCheckout();
        _w.PayOs.Query = o => Make.State(o, 2000000m, "PAID", 2000000, "REF-SYNC");

        await Synchronize(intent.PaymentIntentId);

        Assert.Equal(InvoiceStatus.PAID, invoice.Status);
    }

    [Fact]
    public async Task FailedQueryStillBacksOff()
    {
        var (_, intent) = _w.PlatformCheckout();
        _w.PayOs.Query = _ => throw new HttpRequestException("merchant down");

        await Assert.ThrowsAsync<HttpRequestException>(() => Synchronize(intent.PaymentIntentId));

        Assert.Equal(TestData.T0, intent.UpdatedAt);
        Assert.Equal(PaymentIntentStatus.PENDING, intent.Status);
    }

    [Fact]
    public async Task UnknownIntentIsNotFound()
    {
        await Expect.Failure(() => Synchronize(Guid.NewGuid()), "PAYMENT_INTENT_NOT_FOUND");
        Assert.Empty(_w.Ledger.Transactions);
    }
}
