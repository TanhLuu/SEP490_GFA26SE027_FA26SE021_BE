using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Application.Features.Payments.Commands.Refresh;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.UnitTests.Common;
using Xunit;

namespace BizConnect.BillingPayment.UnitTests.Features.Payments.Commands.Refresh;

public sealed class RefreshCommandHandlerTests
{
    private readonly PaymentWorld _w = new();

    private Task Refresh(Guid intent, BillingIdentity? who = null) =>
        new RefreshCommandHandler(_w.Settlement(), _w.Ledger, Who.Actor(who ?? Who.SuperAdmin())).Handle(new RefreshCommand(intent), default);

    [Fact]
    public async Task PaidCheckoutSettlesInvoice()
    {
        var (invoice, intent) = _w.PlatformCheckout();
        _w.PayOs.Query = o => Make.State(o, 2000000m, "PAID", 2000000, "REF001");

        await Refresh(intent.PaymentIntentId);

        Assert.Equal(PaymentIntentStatus.SUCCEEDED, intent.Status);
        Assert.Equal(InvoiceStatus.PAID, invoice.Status);
        Assert.Equal("PAYOS-REF001", Assert.Single(_w.Ledger.Transactions).ProviderTransactionId);
        Assert.Equal(invoice.InvoiceId, Assert.Single(_w.Ledger.Transactions).InvoiceId);
        Assert.Equal(invoice.PaidAmount, await _w.Ledger.ReceivedAsync(invoice.InvoiceId, default));
        Assert.Single(_w.Ledger.Receipts);
    }

    [Fact]
    public async Task UnderpaymentDoesNotSettle()
    {
        var (invoice, intent) = _w.PlatformCheckout();
        _w.PayOs.Query = o => Make.State(o, 2000000m, "UNDERPAID", 1000000, "REF002");

        await Refresh(intent.PaymentIntentId);

        Assert.Equal(InvoiceStatus.ISSUED, invoice.Status);
        Assert.Equal(1000000m, intent.ProviderAmountPaid);
    }

    [Fact]
    public Task UnrelatedCompanyIsForbidden()
    {
        var (_, intent) = _w.PlatformCheckout();
        return Assert.ThrowsAsync<BillingException>(() => Refresh(intent.PaymentIntentId, Who.Owner(Guid.NewGuid())));
    }
}
