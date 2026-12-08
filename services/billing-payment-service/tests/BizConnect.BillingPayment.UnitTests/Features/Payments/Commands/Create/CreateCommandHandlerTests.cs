using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Application.Features.Payments.Commands.Create;
using BizConnect.BillingPayment.Application.Features.Payments;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.UnitTests.Common;
using Xunit;

namespace BizConnect.BillingPayment.UnitTests.Features.Payments.Commands.Create;

public sealed class CreateCommandHandlerTests
{
    private readonly PaymentWorld _w = new();

    private Task<PaymentLaunch> Pay(Invoice invoice, BillingIdentity? who = null, Guid? request = null, string? returnPath = null) =>
        new CreateCommandHandler(_w.Checkout(who ?? Who.Owner(_w.Company)))
            .Handle(new CreateCommand(invoice.InvoiceId, new CreatePaymentIntent(request ?? Guid.NewGuid(), ReturnPath: returnPath)), default);

    [Fact]
    public async Task AmountBelowPayOsMinimum()
    {
        _w.Receiving();

        await Expect.Failure(() => Pay(_w.MemberInvoice(999m)), "PAYMENT_AMOUNT_UNSUPPORTED");
        Assert.Empty(_w.Ledger.Intents);
    }

    [Fact]
    public async Task LinkToAnotherBankAccountIsNotHandedOut()
    {
        var account = _w.Receiving();
        account.ProviderBankBin = "970436";
        account.ProviderAccountNumber = "0123456789";
        account.ProviderAccountName = "HIEP HOI DOANH NGHIEP";
        _w.PayOs.Bank = new("970436", "9999999999", "NGUOI KHAC");
        var cancelled = new List<long>();
        _w.PayOs.Cancel = code => { cancelled.Add(code); return new(code, 500000, 0, "CANCELLED", null, null); };

        await Expect.Failure(() => Pay(_w.MemberInvoice()), "PAYOUT_BANK_ACCOUNT_CHANGED");
        var intent = Assert.Single(_w.Ledger.Intents.Values);
        Assert.Equal(PaymentIntentStatus.FAILED, intent.Status);
        Assert.Null(intent.CheckoutUrl);
        Assert.Single(cancelled);
    }

    [Fact]
    public async Task CreatesPayOsCheckoutForValidInvoice()
    {
        _w.Receiving();
        var launch = await Pay(_w.MemberInvoice());
        Assert.StartsWith("https://pay.payos.vn/web/", launch.PayUrl);
    }
}
