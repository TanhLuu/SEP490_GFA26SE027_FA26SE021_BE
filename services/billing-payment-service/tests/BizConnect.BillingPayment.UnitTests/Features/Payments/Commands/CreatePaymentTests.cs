using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Application.Features.Payments;
using BizConnect.BillingPayment.Application.Features.Payments.Commands.Create;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.UnitTests.Common;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.BillingPayment.UnitTests.Features.Payments.Commands;

public sealed class CreatePaymentTests
{
    private readonly PaymentWorld _w = new();

    private Task<PaymentLaunch> Pay(Invoice invoice, BillingIdentity? who = null, Guid? request = null, string? returnPath = null) =>
        new CreateCommandHandler(_w.Checkout(who ?? Who.Owner(_w.Company)), _w.Clock)
            .Handle(new CreateCommand(invoice.InvoiceId, new CreatePaymentIntent(request ?? Guid.NewGuid(), ReturnPath: returnPath)), default);

    [Fact, UnitCase("FN-053-01", "UTCID11", "B", Pre = "Invoice total 999 VND", Input = "create payment", Return = "No checkout", Exception = "BillingException 422 PAYMENT_AMOUNT_UNSUPPORTED")]
    public async Task FN053_01_UTCID11_AmountBelowPayOsMinimum()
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
    public async Task IntermediaryNumberOfSameHolderIsAccepted()
    {
        var account = _w.Receiving();
        (account.ProviderBankBin, account.ProviderAccountNumber, account.ProviderAccountName) = ("970422", "VQRQACXJ4123", "LUU TIEN ANH");
        _w.PayOs.Bank = new("970422", "VQRQACXJ9999", "Luu Tien Anh");

        var launch = await Pay(_w.MemberInvoice());

        Assert.NotNull(launch.PayUrl);
        Assert.Equal(PaymentIntentStatus.PENDING, Assert.Single(_w.Ledger.Intents.Values).Status);
    }

    [Fact, UnitCase("FN-053-01", "UTCID06", "A", Pre = "Association has no ACTIVE default receiving account", Input = "create payment", Return = "No checkout",
        Exception = "BillingException 422 TENANT_PAYMENT_CONFIGURATION_NOT_AVAILABLE")]
    public Task FN053_01_UTCID06_NoReceivingAccount() => Expect.Failure(() => Pay(_w.MemberInvoice()), "TENANT_PAYMENT_CONFIGURATION_NOT_AVAILABLE");

    [Fact, UnitCase("FN-053-01", "UTCID07", "A", Pre = "Invoice already PAID", Input = "create payment", Return = "No checkout", Exception = "BillingException 409 INVOICE_NOT_PAYABLE")]
    public Task FN053_01_UTCID07_PaidInvoice()
    {
        _w.Receiving();
        return Expect.Failure(() => Pay(_w.MemberInvoice(status: InvoiceStatus.PAID)), "INVOICE_NOT_PAYABLE");
    }

    [Fact, UnitCase("FN-053-01", "UTCID08", "A", Pre = "Owner of another company", Input = "pay C1's invoice", Return = "No checkout", Exception = "BillingException 403 PAYMENT_SCOPE_FORBIDDEN")]
    public Task FN053_01_UTCID08_OnlyThePayerPays() => Expect.Failure(() => Pay(_w.MemberInvoice(), Who.Owner(Guid.NewGuid())), "PAYMENT_SCOPE_FORBIDDEN");

    [Fact, UnitCase("FN-053-01", "UTCID09", "A", Pre = "Previous FAILED checkout shows 1,000 VND received at PayOS", Input = "pay again", Return = "No new checkout",
        Exception = "BillingException 409 PAYMENT_REQUIRES_RECONCILIATION")]
    public Task FN053_01_UTCID09_MoneySeenNeedsReconciliation()
    {
        _w.Receiving();
        var invoice = _w.MemberInvoice();
        _w.Attempt(invoice, PaymentIntentStatus.FAILED).ProviderAmountPaid = 1000m;

        return Expect.Failure(() => Pay(invoice), "PAYMENT_REQUIRES_RECONCILIATION");
    }

    [Fact, UnitCase("FN-053-01", "UTCID10", "A", Pre = "Request id R already used for invoice X", Input = "pay invoice Y with R", Return = "No new checkout",
        Exception = "BillingException 409 PAYMENT_REQUEST_CONFLICT")]
    public Task FN053_01_UTCID10_RequestIdCannotBeReused()
    {
        _w.Receiving();
        var used = _w.Attempt(_w.MemberInvoice(), PaymentIntentStatus.CANCELLED);

        return Expect.Failure(() => Pay(_w.MemberInvoice(), request: used.ClientRequestId), "PAYMENT_REQUEST_CONFLICT");
    }

    [Fact, UnitCase("FN-053-01", "UTCID12", "B", Pre = "Invoice due exactly now", Input = "pay at the due time", Return = "No new checkout",
        Exception = "BillingException 409 PAYMENT_DEADLINE_EXPIRED")]
    public Task FN053_01_UTCID12_DueNowIsTooLate()
    {
        _w.Receiving();
        return Expect.Failure(() => Pay(_w.MemberInvoice(due: TestData.T0)), "PAYMENT_DEADLINE_EXPIRED");
    }

    [Fact, UnitCase("FN-053-01", "UTCID13", "B", Pre = "Invoice due 1 second from now", Input = "pay now", Return = "New intent PENDING")]
    public async Task FN053_01_UTCID13_OneSecondBeforeDueIsAllowed()
    {
        _w.Receiving();
        Assert.Equal(PaymentIntentStatus.PENDING, (await Pay(_w.MemberInvoice(due: TestData.T0.AddSeconds(1)))).Intent.Status);
    }

}
