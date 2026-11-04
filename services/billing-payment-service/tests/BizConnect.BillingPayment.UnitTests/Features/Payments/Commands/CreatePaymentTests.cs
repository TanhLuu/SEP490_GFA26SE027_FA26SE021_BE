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

    // FN-053-01 Open checkout and create payment request
    [Fact, UnitCase("FN-053-01", "UTCID01", "N", Pre = "Owner of C1; ISSUED invoice 500,000; association has an ACTIVE default PayOS account", Input = "create payment",
        Return = "Intent PENDING; PayOS link returned for 500,000")]
    public async Task FN053_01_UTCID01_OpensPayOsCheckout()
    {
        _w.Receiving();

        var launch = await Pay(_w.MemberInvoice());

        Assert.Equal(PaymentIntentStatus.PENDING, launch.Intent.Status);
        Assert.NotNull(launch.PayUrl);
        Assert.Equal(500000, Assert.Single(_w.PayOs.Created).Amount);
    }

    [Fact, UnitCase("FN-053-01", "UTCID02", "B", Pre = "Invoice total 999 VND", Input = "create payment", Return = "No checkout", Exception = "BillingException 422 PAYMENT_AMOUNT_UNSUPPORTED")]
    public async Task FN053_01_UTCID02_AmountBelowPayOsMinimum()
    {
        _w.Receiving();

        await Expect.Failure(() => Pay(_w.MemberInvoice(999m)), "PAYMENT_AMOUNT_UNSUPPORTED");
        Assert.Empty(_w.Ledger.Intents);
    }

    [Fact, UnitCase("FN-053-01", "UTCID03", "A", Pre = "Association has no ACTIVE default receiving account", Input = "create payment", Return = "No checkout",
        Exception = "BillingException 422 TENANT_PAYMENT_CONFIGURATION_NOT_AVAILABLE")]
    public Task FN053_01_UTCID03_NoReceivingAccount() => Expect.Failure(() => Pay(_w.MemberInvoice()), "TENANT_PAYMENT_CONFIGURATION_NOT_AVAILABLE");

    [Fact, UnitCase("FN-053-01", "UTCID04", "A", Pre = "Invoice already PAID", Input = "create payment", Return = "No checkout", Exception = "BillingException 409 INVOICE_NOT_PAYABLE")]
    public Task FN053_01_UTCID04_PaidInvoice()
    {
        _w.Receiving();
        return Expect.Failure(() => Pay(_w.MemberInvoice(status: InvoiceStatus.PAID)), "INVOICE_NOT_PAYABLE");
    }

    [Fact, UnitCase("FN-053-01", "UTCID05", "A", Pre = "Owner of another company", Input = "pay C1's invoice", Return = "No checkout", Exception = "BillingException 403 PAYMENT_SCOPE_FORBIDDEN")]
    public Task FN053_01_UTCID05_OnlyThePayerPays() => Expect.Failure(() => Pay(_w.MemberInvoice(), Who.Owner(Guid.NewGuid())), "PAYMENT_SCOPE_FORBIDDEN");

    [Fact, UnitCase("FN-053-01", "UTCID06", "A", Pre = "Owner of C1", Input = "returnPath='https://evil.example/pay'", Return = "No checkout", Exception = "BillingException 400 INVALID_RETURN_PATH")]
    public Task FN053_01_UTCID06_ExternalReturnPathIsRejected() =>
        Expect.Failure(() => Pay(_w.MemberInvoice(), returnPath: "https://evil.example/pay"), "INVALID_RETURN_PATH");

    [Fact, UnitCase("FN-053-01", "UTCID07", "N", Pre = "Association admin; ISSUED platform invoice 2,000,000", Input = "create payment",
        Return = "Intent PENDING to the platform account for 2,000,000")]
    public async Task FN053_01_UTCID07_AssociationPaysPlatformInvoice()
    {
        var launch = await Pay(_w.Ledger.Add(Make.Platform(_w.Tenant)), Who.Association(_w.Tenant));

        Assert.Equal(PaymentIntentStatus.PENDING, launch.Intent.Status);
        Assert.Equal(2000000, Assert.Single(_w.PayOs.Created).Amount);
    }

    // FN-053-03 Retry payment when allowed
    [Fact, UnitCase("FN-053-03", "UTCID01", "N", Pre = "Previous checkout CANCELLED, no money received", Input = "pay again with a new request id",
        Return = "New intent PENDING; invoice has 2 attempts")]
    public async Task FN053_03_UTCID01_RetryAfterCancelledCheckout()
    {
        _w.Receiving();
        var invoice = _w.MemberInvoice();
        _w.Attempt(invoice, PaymentIntentStatus.CANCELLED);

        Assert.Equal(PaymentIntentStatus.PENDING, (await Pay(invoice)).Intent.Status);
        Assert.Equal(2, _w.Ledger.Intents.Count);
    }

    [Fact, UnitCase("FN-053-03", "UTCID02", "A", Pre = "Previous FAILED checkout shows 1,000 VND received at PayOS", Input = "pay again", Return = "No new checkout",
        Exception = "BillingException 409 PAYMENT_REQUIRES_RECONCILIATION")]
    public Task FN053_03_UTCID02_MoneySeenNeedsReconciliation()
    {
        _w.Receiving();
        var invoice = _w.MemberInvoice();
        _w.Attempt(invoice, PaymentIntentStatus.FAILED).ProviderAmountPaid = 1000m;

        return Expect.Failure(() => Pay(invoice), "PAYMENT_REQUIRES_RECONCILIATION");
    }

    [Fact, UnitCase("FN-053-03", "UTCID03", "A", Pre = "Request id R already used for invoice X", Input = "pay invoice Y with R", Return = "No new checkout",
        Exception = "BillingException 409 PAYMENT_REQUEST_CONFLICT")]
    public Task FN053_03_UTCID03_RequestIdCannotBeReused()
    {
        _w.Receiving();
        var used = _w.Attempt(_w.MemberInvoice(), PaymentIntentStatus.CANCELLED);

        return Expect.Failure(() => Pay(_w.MemberInvoice(), request: used.ClientRequestId), "PAYMENT_REQUEST_CONFLICT");
    }

    [Fact, UnitCase("FN-053-03", "UTCID04", "A", Pre = "PayOS refuses to create the link", Input = "pay again", Return = "Intent FAILED; no payment link")]
    public async Task FN053_03_UTCID04_ProviderRefusalMarksFailed()
    {
        _w.Receiving();
        _w.PayOs.Accept = false;

        var launch = await Pay(_w.MemberInvoice());

        Assert.Equal(PaymentIntentStatus.FAILED, launch.Intent.Status);
        Assert.Null(launch.PayUrl);
    }

    [Fact, UnitCase("FN-053-03", "UTCID05", "B", Pre = "Invoice due exactly now", Input = "pay at the due time", Return = "No new checkout",
        Exception = "BillingException 409 PAYMENT_DEADLINE_EXPIRED")]
    public Task FN053_03_UTCID05_DueNowIsTooLate()
    {
        _w.Receiving();
        return Expect.Failure(() => Pay(_w.MemberInvoice(due: TestData.T0)), "PAYMENT_DEADLINE_EXPIRED");
    }

    [Fact, UnitCase("FN-053-03", "UTCID06", "B", Pre = "Invoice due 1 second from now", Input = "pay now", Return = "New intent PENDING")]
    public async Task FN053_03_UTCID06_OneSecondBeforeDueIsAllowed()
    {
        _w.Receiving();
        Assert.Equal(PaymentIntentStatus.PENDING, (await Pay(_w.MemberInvoice(due: TestData.T0.AddSeconds(1)))).Intent.Status);
    }

    [Fact, UnitCase("FN-053-01", "UTCID08", "A", Pre = "Owner of C1", Input = "empty request id", Return = "No checkout", Exception = "BillingException 400 INVALID_PAYMENT_REQUEST")]
    public Task FN053_01_UTCID08_RequestIdIsRequired() => Expect.Failure(() => Pay(_w.MemberInvoice(), request: Guid.Empty), "INVALID_PAYMENT_REQUEST");

    [Fact, UnitCase("FN-053-01", "UTCID09", "N", Pre = "Owner of C1; receiving account ready", Input = "return path '/business/invoices'", Return = "Intent PENDING")]
    public async Task FN053_01_UTCID09_InternalReturnPathIsAccepted()
    {
        _w.Receiving();

        Assert.Equal(PaymentIntentStatus.PENDING, (await Pay(_w.MemberInvoice(), returnPath: "/business/invoices")).Intent.Status);
    }

    [Fact, UnitCase("FN-053-03", "UTCID07", "A", Pre = "Two checkouts of the invoice still PENDING", Input = "pay again", Return = "No new checkout; PayOS not called",
        Exception = "BillingException 409 PAYMENT_REQUIRES_RECONCILIATION")]
    public async Task FN053_03_UTCID07_TwoOpenCheckoutsNeedReconciliation()
    {
        _w.Receiving();
        var invoice = _w.MemberInvoice();
        _w.Attempt(invoice);
        _w.Attempt(invoice);

        await Expect.Failure(() => Pay(invoice), "PAYMENT_REQUIRES_RECONCILIATION");
        Assert.Empty(_w.PayOs.Created);
    }

    [Fact, UnitCase("FN-053-03", "UTCID08", "N", Pre = "Previous checkout FAILED, no money received", Input = "pay again", Return = "New intent PENDING")]
    public async Task FN053_03_UTCID08_RetryAfterFailedCheckout()
    {
        _w.Receiving();
        var invoice = _w.MemberInvoice();
        _w.Attempt(invoice, PaymentIntentStatus.FAILED);

        Assert.Equal(PaymentIntentStatus.PENDING, (await Pay(invoice)).Intent.Status);
    }

    [Fact, UnitCase("FN-053-03", "UTCID09", "N", Pre = "Previous checkout EXPIRED", Input = "pay again", Return = "New intent PENDING; PayOS called once")]
    public async Task FN053_03_UTCID09_RetryAfterExpiredCheckout()
    {
        _w.Receiving();
        var invoice = _w.MemberInvoice();
        _w.Attempt(invoice, PaymentIntentStatus.EXPIRED);

        await Pay(invoice);

        Assert.Single(_w.PayOs.Created);
    }
}
