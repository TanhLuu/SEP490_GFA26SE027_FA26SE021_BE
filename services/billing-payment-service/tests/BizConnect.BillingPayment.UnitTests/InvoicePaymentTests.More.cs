using BizConnect.BillingPayment.Application.Configuration;
using BizConnect.BillingPayment.Application.Invoices;
using BizConnect.BillingPayment.Application.Payments;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.BillingPayment.UnitTests;

/// <summary>Additional FN-052…056 cases so each function meets the 100 test cases/KLOC norm.</summary>
public sealed partial class InvoicePaymentTests
{
    private Task<PaymentLaunch> Pay(Invoice invoice, BillingIdentity? who = null, Guid? request = null, string? returnPath = null)
        => Payments(who ?? Who.Owner(_company)).CreateAsync(invoice.InvoiceId, new CreatePaymentIntent(request ?? Guid.NewGuid(), ReturnPath: returnPath), default);
    private PaymentIntent Attempt(Invoice invoice, PaymentIntentStatus status)
    {
        var intent = Make.Intent(invoice, _channel.PaymentChannelId, status);
        _ledger.Intents[intent.PaymentIntentId] = intent;
        return intent;
    }

    // FN-052-01
    [Fact, UnitCase("FN-052-01", "UTCID08", "A", Pre = "Business owner of C1", Input = "list invoices with tenantId = Guid.Empty",
        Return = "No data", Exception = "BillingException 400 INVALID_TENANT_ID")]
    public async Task FN052_01_UTCID08_OwnerWithoutTenant()
        => Assert.Equal("INVALID_TENANT_ID", await Code(() => Invoices(Who.Owner(_company)).ListAsync(new InvoiceQuery { TenantId = Guid.Empty }, default)));

    // FN-052-02
    [Fact, UnitCase("FN-052-02", "UTCID07", "B", Pre = "Invoice VOID (500,000 not paid)", Input = "checkout summary by owner",
        Return = "Remaining amount 0 (nothing left to pay)")]
    public async Task FN052_02_UTCID07_VoidSummary()
        => Assert.Equal(0m, (await Payments(Who.Owner(_company)).CheckoutSummaryAsync(Add(Make.Membership(_tenant, _company, status: InvoiceStatus.VOID)).InvoiceId, default)).RemainingAmount);

    [Fact, UnitCase("FN-052-02", "UTCID08", "A", Pre = "Invoice id unknown", Input = "checkout summary",
        Return = "No data", Exception = "BillingException 404 INVOICE_NOT_FOUND")]
    public async Task FN052_02_UTCID08_SummaryUnknown()
        => Assert.Equal("INVOICE_NOT_FOUND", await Code(() => Payments(Who.Owner(_company)).CheckoutSummaryAsync(Guid.NewGuid(), default)));

    [Fact, UnitCase("FN-052-02", "UTCID09", "N", Pre = "Association admin of T1 (receiver, not payer)", Input = "checkout summary of a T1 member invoice",
        Return = "Summary returned (read access)")]
    public async Task FN052_02_UTCID09_ReceiverReadsSummary()
        => Assert.Equal(InvoiceStatus.ISSUED, (await Payments(Who.Association(_tenant)).CheckoutSummaryAsync(Add(Make.Membership(_tenant, _company)).InvoiceId, default)).Status);

    // FN-053-01
    [Fact, UnitCase("FN-053-01", "UTCID07", "A", Pre = "Owner of C1", Input = "clientRequestId = Guid.Empty",
        Return = "No intent", Exception = "BillingException 400 INVALID_PAYMENT_REQUEST")]
    public async Task FN053_01_UTCID07_EmptyRequestId()
        => Assert.Equal("INVALID_PAYMENT_REQUEST", await Code(() => Pay(Add(Make.Membership(_tenant, _company)), request: Guid.Empty)));

    [Fact, UnitCase("FN-053-01", "UTCID08", "N", Pre = "Owner of C1; T1 receiving account ready", Input = "returnPath='/business/invoices'",
        Return = "Intent PENDING")]
    public async Task FN053_01_UTCID08_ValidReturnPath()
    {
        Receiving();
        Assert.Equal(PaymentIntentStatus.PENDING, (await Pay(Add(Make.Membership(_tenant, _company)), returnPath: "/business/invoices")).Intent.Status);
    }

    [Fact, UnitCase("FN-053-01", "UTCID09", "A", Pre = "Owner of C1", Input = "returnPath='/business//evil'",
        Return = "No intent", Exception = "BillingException 400 INVALID_RETURN_PATH")]
    public async Task FN053_01_UTCID09_DoubleSlashPath()
        => Assert.Equal("INVALID_RETURN_PATH", await Code(() => Pay(Add(Make.Membership(_tenant, _company)), returnPath: "/business//evil")));

    [Fact, UnitCase("FN-053-01", "UTCID10", "A", Pre = "Association admin of T1 (receiver, not payer)", Input = "create payment for a member invoice",
        Return = "No intent", Exception = "BillingException 403 PAYMENT_SCOPE_FORBIDDEN")]
    public async Task FN053_01_UTCID10_ReceiverCannotPay()
        => Assert.Equal("PAYMENT_SCOPE_FORBIDDEN", await Code(() => Pay(Add(Make.Membership(_tenant, _company)), Who.Association(_tenant))));

    [Fact, UnitCase("FN-053-01", "UTCID11", "A", Pre = "T1 receiving account exists but INACTIVE", Input = "create payment",
        Return = "No intent", Exception = "BillingException 422 TENANT_PAYMENT_CONFIGURATION_NOT_AVAILABLE")]
    public async Task FN053_01_UTCID11_InactiveReceiving()
    {
        Receiving().Status = ActiveStatus.INACTIVE;
        Assert.Equal("TENANT_PAYMENT_CONFIGURATION_NOT_AVAILABLE", await Code(() => Pay(Add(Make.Membership(_tenant, _company)))));
    }

    [Fact, UnitCase("FN-053-01", "UTCID12", "A", Pre = "Receiving account points at unsupported channel PAYOS_QR", Input = "create payment",
        Return = "No intent", Exception = "BillingException 422 TENANT_PAYMENT_CHANNEL_UNSUPPORTED")]
    public async Task FN053_01_UTCID12_UnsupportedChannel()
    {
        var channel = Make.PayOsChannel(code: "PAYOS_QR");
        _ledger.Channels[channel.PaymentChannelId] = channel;
        Receiving().PaymentChannelId = channel.PaymentChannelId;
        Assert.Equal("TENANT_PAYMENT_CHANNEL_UNSUPPORTED", await Code(() => Pay(Add(Make.Membership(_tenant, _company)))));
    }

    [Fact, UnitCase("FN-053-01", "UTCID13", "N", Pre = "Association admin of T1; ISSUED platform invoice 2,000,000; PayOS channel ACTIVE", Input = "create payment",
        Return = "Intent PENDING to the platform account; PayOS order 2,000,000")]
    public async Task FN053_01_UTCID13_PlatformInvoice()
    {
        var launch = await Pay(Add(Make.Platform(_tenant)), Who.Association(_tenant));
        Assert.Equal(PaymentIntentStatus.PENDING, launch.Intent.Status);
        Assert.Equal(2000000, Assert.Single(_payos.Created).Amount);
    }

    // FN-053-03
    [Fact, UnitCase("FN-053-03", "UTCID06", "A", Pre = "Two checkouts of the invoice are still PENDING", Input = "retry payment",
        Return = "No new intent", Exception = "BillingException 409 PAYMENT_REQUIRES_RECONCILIATION")]
    public async Task FN053_03_UTCID06_TwoOpenAttempts()
    {
        Receiving();
        var invoice = Add(Make.Membership(_tenant, _company));
        Attempt(invoice, PaymentIntentStatus.PENDING);
        Attempt(invoice, PaymentIntentStatus.PENDING);
        Assert.Equal("PAYMENT_REQUIRES_RECONCILIATION", await Code(() => Pay(invoice)));
        Assert.Empty(_payos.Created);
    }

    [Fact, UnitCase("FN-053-03", "UTCID07", "N", Pre = "Previous intent FAILED with no money received", Input = "retry payment",
        Return = "New intent PENDING")]
    public async Task FN053_03_UTCID07_RetryAfterFailed()
    {
        Receiving();
        var invoice = Add(Make.Membership(_tenant, _company));
        Attempt(invoice, PaymentIntentStatus.FAILED);
        Assert.Equal(PaymentIntentStatus.PENDING, (await Pay(invoice)).Intent.Status);
    }

    [Fact, UnitCase("FN-053-03", "UTCID08", "N", Pre = "Previous intent EXPIRED", Input = "retry payment",
        Return = "New intent PENDING; PayOS called once")]
    public async Task FN053_03_UTCID08_RetryAfterExpired()
    {
        Receiving();
        var invoice = Add(Make.Membership(_tenant, _company));
        Attempt(invoice, PaymentIntentStatus.EXPIRED);
        await Pay(invoice);
        Assert.Single(_payos.Created);
    }

    [Fact, UnitCase("FN-053-03", "UTCID09", "B", Pre = "Invoice due 1 second from now", Input = "retry payment at T0",
        Return = "New intent PENDING")]
    public async Task FN053_03_UTCID09_DueInOneSecond()
    {
        Receiving();
        Assert.Equal(PaymentIntentStatus.PENDING, (await Pay(Add(Make.Membership(_tenant, _company, due: T0.AddSeconds(1))))).Intent.Status);
    }

    [Fact, UnitCase("FN-053-03", "UTCID10", "A", Pre = "Event fee invoice whose seat hold ended at T0", Input = "retry payment",
        Return = "No new intent", Exception = "BillingException 409 EVENT_PAYMENT_HOLD_EXPIRED")]
    public async Task FN053_03_UTCID10_EventHoldExpired()
    {
        Receiving();
        var invoice = Make.Membership(_tenant, _company, due: T0);
        invoice.SourceType = InvoiceSourceType.EVENT_FEE;
        Assert.Equal("EVENT_PAYMENT_HOLD_EXPIRED", await Code(() => Pay(Add(invoice))));
    }

    [Fact, UnitCase("FN-053-03", "UTCID11", "A", Pre = "Previous CANCELLED intent shows 500 VND received", Input = "retry payment",
        Return = "No new intent", Exception = "BillingException 409 PAYMENT_REQUIRES_RECONCILIATION")]
    public async Task FN053_03_UTCID11_CancelledButMoneySeen()
    {
        Receiving();
        var invoice = Add(Make.Membership(_tenant, _company));
        Attempt(invoice, PaymentIntentStatus.CANCELLED).ProviderAmountPaid = 500m;
        Assert.Equal("PAYMENT_REQUIRES_RECONCILIATION", await Code(() => Pay(invoice)));
    }

    [Fact, UnitCase("FN-053-03", "UTCID12", "A", Pre = "Request without verified identity", Input = "retry payment",
        Return = "No new intent", Exception = "BillingException 401 UNAUTHENTICATED")]
    public async Task FN053_03_UTCID12_Unauthenticated()
    {
        var service = new PaymentService(_ledger, Who.Actor(null), new PayOsRuntime(), _payos, new FixedClock(T0), Destinations(), new OpenActivity());
        Assert.Equal("UNAUTHENTICATED", await Code(() => service.CreateAsync(Add(Make.Membership(_tenant, _company)).InvoiceId, new CreatePaymentIntent(Guid.NewGuid()), default)));
    }

    // FN-054-02
    [Fact, UnitCase("FN-054-02", "UTCID06", "A", Pre = "Invoice already VOID (one status event sent)", Input = "association admin voids again",
        Return = "No second event", Exception = "BillingException INVALID_INVOICE_TRANSITION")]
    public async Task FN054_02_UTCID06_VoidTwice()
    {
        var invoice = Add(Make.Membership(_tenant, _company));
        var service = Invoices(Who.Association(_tenant));
        await service.ActAsync(_tenant, invoice.InvoiceId, InvoiceStatus.VOID, Version(), default);
        Assert.Equal("INVALID_INVOICE_TRANSITION", await Code(() => service.ActAsync(_tenant, invoice.InvoiceId, InvoiceStatus.VOID, Version(invoice.Version), default)));
        Assert.Single(_ledger.Events);
    }

    [Fact, UnitCase("FN-054-02", "UTCID07", "N", Pre = "ISSUED membership invoice", Input = "association admin voids it",
        Return = "History row ISSUED -> VOID")]
    public async Task FN054_02_UTCID07_HistoryRow()
    {
        var invoice = Add(Make.Membership(_tenant, _company));
        await Invoices(Who.Association(_tenant)).ActAsync(_tenant, invoice.InvoiceId, InvoiceStatus.VOID, Version(), default);
        var row = Assert.Single(_ledger.History);
        Assert.Equal(InvoiceStatus.ISSUED, row.FromStatus);
        Assert.Equal(InvoiceStatus.VOID, row.ToStatus);
    }

    [Fact, UnitCase("FN-054-02", "UTCID08", "N", Pre = "Platform invoice with open checkout; PayOS cancel answers EXPIRED", Input = "super admin voids",
        Return = "Invoice VOID; status event emitted")]
    public async Task FN054_02_UTCID08_ProviderExpired()
    {
        var (invoice, _) = PlatformCheckout();
        _payos.Query = o => Make.State(o, 2000000m, "PENDING");
        _payos.Cancel = o => Make.State(o, 2000000m, "EXPIRED");
        await Invoices(Who.SuperAdmin()).ActAsync(_tenant, invoice.InvoiceId, InvoiceStatus.VOID, Version(), default);
        Assert.Equal(InvoiceStatus.VOID, invoice.Status);
        Assert.Single(_ledger.Events);
    }
}
