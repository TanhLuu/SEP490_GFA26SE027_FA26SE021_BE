using BizConnect.BillingPayment.Application.Configuration;
using BizConnect.BillingPayment.Application.Finance;
using BizConnect.BillingPayment.Application.Invoices;
using BizConnect.BillingPayment.Application.Payments;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.BillingPayment.UnitTests;

/// <summary>FN-052 invoices and receipts, FN-053 PayOS checkout, FN-054 cancelling unpaid invoices.</summary>
public sealed partial class InvoicePaymentTests
{
    private static readonly DateTimeOffset T0 = Time.T0;
    private readonly Guid _tenant = Guid.NewGuid();
    private readonly Guid _company = Guid.NewGuid();
    private readonly Ledger _ledger = new();
    private readonly PayOs _payos = new();
    private readonly PaymentChannel _channel = Make.PayOsChannel();

    public InvoicePaymentTests() => _ledger.Channels[_channel.PaymentChannelId] = _channel;

    private static async Task<string> Code(Func<Task> action) => (await Assert.ThrowsAsync<BillingException>(action)).Code;
    private PaymentDestinations Destinations() => new(_ledger, new PayOsRuntime(), new NoMerchantCredentials());
    private PaymentService Payments(BillingIdentity who) => new(_ledger, Who.Actor(who), new PayOsRuntime(), _payos, new FixedClock(T0), Destinations(), new OpenActivity());
    private InvoiceService Invoices(BillingIdentity who, bool withPayments = true) =>
        new(_ledger, Who.Actor(who), new BillingServiceActor(), new FixedClock(T0), withPayments ? Payments(who) : null);
    private Invoice Add(Invoice invoice) { _ledger.Invoices[invoice.InvoiceId] = invoice; return invoice; }
    private TenantPaymentConfiguration Receiving()
    {
        var config = Make.DefaultConfiguration(_tenant, _channel.PaymentChannelId);
        _ledger.Configurations[config.TenantPaymentConfigurationId] = config;
        return config;
    }

    // FN-052-01 Search invoices by scope
    [Fact, UnitCase("FN-052-01", "UTCID01", "N", Pre = "Super admin", Input = "fromDate=2026-10-01; toDate=2026-10-31 (Vietnam dates)",
        Return = "Store filter From=2026-09-30T17:00Z, To=2026-10-31T17:00Z")]
    public async Task FN052_01_UTCID01_FinanceList()
    {
        var store = new FinanceStore();
        await new FinanceWorkspaceService(Who.Actor(Who.SuperAdmin()), store).ListAsync(new FinanceInvoiceQuery { FromDate = new(2026, 10, 1), ToDate = new(2026, 10, 31) }, default);
        Assert.Equal(new DateTimeOffset(2026, 9, 30, 17, 0, 0, TimeSpan.Zero), store.LastFilter!.From);
        Assert.Equal(new DateTimeOffset(2026, 10, 31, 17, 0, 0, TimeSpan.Zero), store.LastFilter.To);
    }

    [Fact, UnitCase("FN-052-01", "UTCID02", "A", Pre = "Association admin of T1", Input = "open platform finance workspace",
        Return = "No data", Exception = "BillingException 403 PLATFORM_FINANCE_FORBIDDEN")]
    public async Task FN052_01_UTCID02_AssociationForbidden()
        => Assert.Equal("PLATFORM_FINANCE_FORBIDDEN", await Code(() => new FinanceWorkspaceService(Who.Actor(Who.Association(_tenant)), new FinanceStore()).ListAsync(new FinanceInvoiceQuery(), default)));

    [Fact, UnitCase("FN-052-01", "UTCID03", "B", Pre = "Super admin", Input = "period 2025-10-31 .. 2026-10-31 (365 days apart)",
        Return = "List returned")]
    public async Task FN052_01_UTCID03_Period365()
    {
        var store = new FinanceStore();
        await new FinanceWorkspaceService(Who.Actor(Who.SuperAdmin()), store).ListAsync(new FinanceInvoiceQuery { FromDate = new(2025, 10, 31), ToDate = new(2026, 10, 31) }, default);
        Assert.NotNull(store.LastFilter);
    }

    [Fact, UnitCase("FN-052-01", "UTCID04", "B", Pre = "Super admin", Input = "period 2025-10-30 .. 2026-10-31 (366 days apart)",
        Return = "No data", Exception = "BillingException 400 INVALID_FINANCE_PERIOD")]
    public async Task FN052_01_UTCID04_Period366()
        => Assert.Equal("INVALID_FINANCE_PERIOD", await Code(() => new FinanceWorkspaceService(Who.Actor(Who.SuperAdmin()), new FinanceStore())
            .ListAsync(new FinanceInvoiceQuery { FromDate = new(2025, 10, 30), ToDate = new(2026, 10, 31) }, default)));

    [Fact, UnitCase("FN-052-01", "UTCID05", "N", Pre = "Business owner of company C1; 1 own invoice and 1 of another company in T1", Input = "list invoices of T1",
        Return = "Query forced to payer COMPANY C1; 1 invoice")]
    public async Task FN052_01_UTCID05_OwnerSeesOwn()
    {
        Add(Make.Membership(_tenant, _company));
        Add(Make.Membership(_tenant, Guid.NewGuid()));
        var page = await Invoices(Who.Owner(_company)).ListAsync(new InvoiceQuery { TenantId = _tenant }, default);
        Assert.Equal(_company, _ledger.LastQuery!.PayerId);
        Assert.Single(page.Items);
    }

    [Fact, UnitCase("FN-052-01", "UTCID06", "A", Pre = "Business owner of company C1", Input = "filter payerId = another company",
        Return = "No data", Exception = "BillingException 403 INVOICE_READ_FORBIDDEN")]
    public async Task FN052_01_UTCID06_OtherPayer()
        => Assert.Equal("INVOICE_READ_FORBIDDEN", await Code(() => Invoices(Who.Owner(_company)).ListAsync(new InvoiceQuery { TenantId = _tenant, PayerId = Guid.NewGuid() }, default)));

    [Fact, UnitCase("FN-052-01", "UTCID07", "B", Pre = "Association admin of T1", Input = "pageSize = 101",
        Return = "No data", Exception = "BillingException 400 INVALID_PAGINATION")]
    public async Task FN052_01_UTCID07_PageSize101()
        => Assert.Equal("INVALID_PAGINATION", await Code(() => Invoices(Who.Association(_tenant)).ListAsync(new InvoiceQuery { TenantId = _tenant, PageSize = 101 }, default)));

    // FN-052-02 View invoice and transaction details
    [Fact, UnitCase("FN-052-02", "UTCID01", "N", Pre = "Super admin; invoice detail exists in workspace", Input = "open invoice detail",
        Return = "Detail with remaining amount 500,000")]
    public async Task FN052_02_UTCID01_FinanceDetail()
    {
        var invoice = Make.Membership(_tenant, _company);
        var store = new FinanceStore();
        store.Details[invoice.InvoiceId] = new FinanceInvoiceDetail(new InvoiceDetail(InvoiceService.View(invoice), [], []), invoice.CreatedAt,
            FinanceWorkspaceService.Remaining(invoice), false, new Page<FinanceAttemptView>([], 1, 20, 0), new Page<FinanceTransactionView>([], 1, 20, 0), []);
        Assert.Equal(500000m, (await new FinanceWorkspaceService(Who.Actor(Who.SuperAdmin()), store).DetailAsync(invoice.InvoiceId, 1, 1, 20, default)).RemainingAmount);
    }

    [Fact, UnitCase("FN-052-02", "UTCID02", "A", Pre = "Super admin", Input = "unknown invoice id",
        Return = "No data", Exception = "BillingException 404 INVOICE_NOT_FOUND")]
    public async Task FN052_02_UTCID02_NotFound()
        => Assert.Equal("INVOICE_NOT_FOUND", await Code(() => new FinanceWorkspaceService(Who.Actor(Who.SuperAdmin()), new FinanceStore()).DetailAsync(Guid.NewGuid(), 1, 1, 20, default)));

    [Fact, UnitCase("FN-052-02", "UTCID03", "N", Pre = "Association admin of T1; membership invoice of T1 with 1 line", Input = "GetAsync(invoice, T1)",
        Return = "Detail with 1 line")]
    public async Task FN052_02_UTCID03_AssociationDetail()
    {
        var invoice = Add(Make.Membership(_tenant, _company));
        _ledger.Lines.Add(new InvoiceLine { InvoiceLineId = Guid.NewGuid(), InvoiceId = invoice.InvoiceId, DescriptionSnapshot = "Membership fee", Quantity = 1, UnitPrice = 500000m, Amount = 500000m });
        Assert.Single((await Invoices(Who.Association(_tenant)).GetAsync(invoice.InvoiceId, _tenant, default)).Lines);
    }

    [Fact, UnitCase("FN-052-02", "UTCID04", "A", Pre = "Association admin of T2", Input = "GetAsync(invoice of T1, T1)",
        Return = "No data", Exception = "BillingException 403 INVOICE_READ_FORBIDDEN")]
    public async Task FN052_02_UTCID04_OtherTenant()
        => Assert.Equal("INVOICE_READ_FORBIDDEN", await Code(() => Invoices(Who.Association(Guid.NewGuid())).GetAsync(Add(Make.Membership(_tenant, _company)).InvoiceId, _tenant, default)));

    [Fact, UnitCase("FN-052-02", "UTCID05", "N", Pre = "Business owner of C1; unpaid invoice 500,000", Input = "checkout summary",
        Return = "Remaining 500,000; status ISSUED")]
    public async Task FN052_02_UTCID05_CheckoutSummary()
        => Assert.Equal(500000m, (await Payments(Who.Owner(_company)).CheckoutSummaryAsync(Add(Make.Membership(_tenant, _company)).InvoiceId, default)).RemainingAmount);

    [Fact, UnitCase("FN-052-02", "UTCID06", "A", Pre = "Business owner of another company", Input = "checkout summary of C1 invoice",
        Return = "No data", Exception = "BillingException 403 PAYMENT_SCOPE_FORBIDDEN")]
    public async Task FN052_02_UTCID06_OtherCompany()
        => Assert.Equal("PAYMENT_SCOPE_FORBIDDEN", await Code(() => Payments(Who.Owner(Guid.NewGuid())).CheckoutSummaryAsync(Add(Make.Membership(_tenant, _company)).InvoiceId, default)));

    // FN-052-03 View issued receipts
    private Receipt PaidWithReceipt()
    {
        var invoice = Add(Make.Membership(_tenant, _company, status: InvoiceStatus.PAID));
        var receipt = new Receipt { ReceiptId = Guid.NewGuid(), InvoiceId = invoice.InvoiceId, PaymentTransactionId = Guid.NewGuid(), ReceiptNumber = "RC-0001", IssuedAt = T0 };
        _ledger.Receipts.Add(receipt);
        return receipt;
    }
    private ReceiptService Receipts(BillingIdentity who) => new(_ledger, _ledger, Who.Actor(who), new FixedClock(T0));

    [Fact, UnitCase("FN-052-03", "UTCID01", "N", Pre = "Paid invoice of C1 with receipt RC-0001", Input = "business owner of C1 opens receipt",
        Return = "Receipt RC-0001")]
    public async Task FN052_03_UTCID01_OwnerReceipt()
        => Assert.Equal("RC-0001", (await Receipts(Who.Owner(_company)).GetAsync(PaidWithReceipt().ReceiptId, default)).ReceiptNumber);

    [Fact, UnitCase("FN-052-03", "UTCID02", "N", Pre = "Paid invoice of T1 with 1 receipt", Input = "association admin of T1 lists receipts of invoice",
        Return = "1 receipt")]
    public async Task FN052_03_UTCID02_AssociationList()
        => Assert.Single(await Receipts(Who.Association(_tenant)).ListAsync(PaidWithReceipt().InvoiceId, default));

    [Fact, UnitCase("FN-052-03", "UTCID03", "A", Pre = "Receipt id does not exist", Input = "open receipt",
        Return = "No data", Exception = "BillingException 404 RECEIPT_NOT_FOUND")]
    public async Task FN052_03_UTCID03_NotFound()
        => Assert.Equal("RECEIPT_NOT_FOUND", await Code(() => Receipts(Who.Owner(_company)).GetAsync(Guid.NewGuid(), default)));

    [Fact, UnitCase("FN-052-03", "UTCID04", "A", Pre = "Receipt belongs to company C1", Input = "owner of another company opens it",
        Return = "No data", Exception = "BillingException 403 PAYMENT_SCOPE_FORBIDDEN")]
    public async Task FN052_03_UTCID04_OtherCompany()
        => Assert.Equal("PAYMENT_SCOPE_FORBIDDEN", await Code(() => Receipts(Who.Owner(Guid.NewGuid())).GetAsync(PaidWithReceipt().ReceiptId, default)));

    [Fact, UnitCase("FN-052-03", "UTCID05", "A", Pre = "Invoice ISSUED, nothing collected", Input = "issue automatic receipt",
        Return = "No receipt", Exception = "BillingException RECEIPT_INVOICE_NOT_COLLECTED")]
    public void FN052_03_UTCID05_NotCollected()
    {
        var invoice = Make.Membership(_tenant, _company);
        var payment = new PaymentTransaction
        {
            PaymentTransactionId = Guid.NewGuid(),
            PaymentIntentId = Guid.NewGuid(),
            TransactionType = TransactionType.PAYMENT,
            Status = PaymentTransactionStatus.SUCCEEDED,
            VerifiedAt = T0,
            Amount = 500000m
        };
        Assert.Equal("RECEIPT_INVOICE_NOT_COLLECTED", Assert.Throws<BillingException>(() => FinancialRules.AutomaticReceipt(invoice, payment, invoice.InvoiceId, T0)).Code);
    }

    // FN-053-01 Open checkout and create payment request
    [Fact, UnitCase("FN-053-01", "UTCID01", "N", Pre = "Owner of C1; ISSUED invoice 500,000; T1 has ACTIVE default PayOS account", Input = "create payment (new clientRequestId)",
        Return = "Intent PENDING; PayOS link returned; PayOS order amount 500,000")]
    public async Task FN053_01_UTCID01_Checkout()
    {
        Receiving();
        var launch = await Payments(Who.Owner(_company)).CreateAsync(Add(Make.Membership(_tenant, _company)).InvoiceId, new CreatePaymentIntent(Guid.NewGuid()), default);
        Assert.Equal(PaymentIntentStatus.PENDING, launch.Intent.Status);
        Assert.NotNull(launch.PayUrl);
        Assert.Equal(500000, Assert.Single(_payos.Created).Amount);
    }

    [Fact, UnitCase("FN-053-01", "UTCID02", "B", Pre = "Invoice total 999 VND", Input = "create payment",
        Return = "No intent", Exception = "BillingException 422 PAYMENT_AMOUNT_UNSUPPORTED")]
    public async Task FN053_01_UTCID02_Amount999()
    {
        Receiving();
        Assert.Equal("PAYMENT_AMOUNT_UNSUPPORTED", await Code(() => Payments(Who.Owner(_company)).CreateAsync(Add(Make.Membership(_tenant, _company, 999m)).InvoiceId, new CreatePaymentIntent(Guid.NewGuid()), default)));
        Assert.Empty(_ledger.Intents);
    }

    [Fact, UnitCase("FN-053-01", "UTCID03", "A", Pre = "T1 has no ACTIVE default receiving account", Input = "create payment",
        Return = "No intent", Exception = "BillingException 422 TENANT_PAYMENT_CONFIGURATION_NOT_AVAILABLE")]
    public async Task FN053_01_UTCID03_NoReceivingAccount()
        => Assert.Equal("TENANT_PAYMENT_CONFIGURATION_NOT_AVAILABLE", await Code(() => Payments(Who.Owner(_company)).CreateAsync(Add(Make.Membership(_tenant, _company)).InvoiceId, new CreatePaymentIntent(Guid.NewGuid()), default)));

    [Fact, UnitCase("FN-053-01", "UTCID04", "A", Pre = "Invoice already PAID", Input = "create payment",
        Return = "No intent", Exception = "BillingException 409 INVOICE_NOT_PAYABLE")]
    public async Task FN053_01_UTCID04_AlreadyPaid()
    {
        Receiving();
        Assert.Equal("INVOICE_NOT_PAYABLE", await Code(() => Payments(Who.Owner(_company)).CreateAsync(Add(Make.Membership(_tenant, _company, status: InvoiceStatus.PAID)).InvoiceId, new CreatePaymentIntent(Guid.NewGuid()), default)));
    }

    [Fact, UnitCase("FN-053-01", "UTCID05", "A", Pre = "Owner of another company", Input = "create payment for C1 invoice",
        Return = "No intent", Exception = "BillingException 403 PAYMENT_SCOPE_FORBIDDEN")]
    public async Task FN053_01_UTCID05_NotPayer()
        => Assert.Equal("PAYMENT_SCOPE_FORBIDDEN", await Code(() => Payments(Who.Owner(Guid.NewGuid())).CreateAsync(Add(Make.Membership(_tenant, _company)).InvoiceId, new CreatePaymentIntent(Guid.NewGuid()), default)));

    [Fact, UnitCase("FN-053-01", "UTCID06", "A", Pre = "Owner of C1", Input = "returnPath = 'https://evil.example/pay'",
        Return = "No intent", Exception = "BillingException 400 INVALID_RETURN_PATH")]
    public async Task FN053_01_UTCID06_ReturnPath()
        => Assert.Equal("INVALID_RETURN_PATH", await Code(() => Payments(Who.Owner(_company)).CreateAsync(Add(Make.Membership(_tenant, _company)).InvoiceId,
            new CreatePaymentIntent(Guid.NewGuid(), ReturnPath: "https://evil.example/pay"), default)));

    // FN-053-02 Look up, refresh and reconcile payment
    private (Invoice Invoice, PaymentIntent Intent) PlatformCheckout(long order = 123456)
    {
        var invoice = Add(Make.Platform(_tenant));
        var intent = Make.Intent(invoice, _channel.PaymentChannelId, order: order);
        _ledger.Intents[intent.PaymentIntentId] = intent;
        return (invoice, intent);
    }

    [Fact, UnitCase("FN-053-02", "UTCID01", "N", Pre = "Platform invoice 2,000,000 with PENDING intent; PayOS reports PAID ref REF001", Input = "refresh by super admin",
        Return = "Intent SUCCEEDED; invoice PAID; 1 transaction PAYOS-REF001; 1 receipt")]
    public async Task FN053_02_UTCID01_RefreshPaid()
    {
        var (invoice, intent) = PlatformCheckout();
        _payos.Query = o => Make.State(o, 2000000m, "PAID", 2000000, "REF001", T0.AddMinutes(-1));
        await Payments(Who.SuperAdmin()).RefreshAsync(intent.PaymentIntentId, default);
        Assert.Equal(PaymentIntentStatus.SUCCEEDED, intent.Status);
        Assert.Equal(InvoiceStatus.PAID, invoice.Status);
        Assert.Equal("PAYOS-REF001", Assert.Single(_ledger.Transactions).ProviderTransactionId);
        Assert.Single(_ledger.Receipts);
    }

    [Fact, UnitCase("FN-053-02", "UTCID02", "N", Pre = "PayOS reports PENDING", Input = "refresh",
        Return = "Intent PENDING; invoice still ISSUED; no transaction")]
    public async Task FN053_02_UTCID02_StillPending()
    {
        var (invoice, intent) = PlatformCheckout();
        _payos.Query = o => Make.State(o, 2000000m, "PENDING");
        await Payments(Who.SuperAdmin()).RefreshAsync(intent.PaymentIntentId, default);
        Assert.Equal(PaymentIntentStatus.PENDING, intent.Status);
        Assert.Equal(InvoiceStatus.ISSUED, invoice.Status);
        Assert.Empty(_ledger.Transactions);
    }

    [Fact, UnitCase("FN-053-02", "UTCID03", "B", Pre = "PayOS reports UNDERPAID 1,000,000 of 2,000,000", Input = "refresh",
        Return = "Invoice still ISSUED; ProviderAmountPaid = 1,000,000")]
    public async Task FN053_02_UTCID03_Underpaid()
    {
        var (invoice, intent) = PlatformCheckout();
        _payos.Query = o => Make.State(o, 2000000m, "UNDERPAID", 1000000, "REF002", T0);
        await Payments(Who.SuperAdmin()).RefreshAsync(intent.PaymentIntentId, default);
        Assert.Equal(InvoiceStatus.ISSUED, invoice.Status);
        Assert.Equal(1000000m, intent.ProviderAmountPaid);
    }

    [Fact, UnitCase("FN-053-02", "UTCID04", "A", Pre = "Payment intent id unknown", Input = "refresh",
        Return = "No data", Exception = "BillingException 404 PAYMENT_INTENT_NOT_FOUND")]
    public async Task FN053_02_UTCID04_NotFound()
        => Assert.Equal("PAYMENT_INTENT_NOT_FOUND", await Code(() => Payments(Who.SuperAdmin()).RefreshAsync(Guid.NewGuid(), default)));

    [Fact, UnitCase("FN-053-02", "UTCID05", "A", Pre = "Platform invoice of T1", Input = "business owner refreshes the intent",
        Return = "No data", Exception = "BillingException 403 PAYMENT_SCOPE_FORBIDDEN")]
    public async Task FN053_02_UTCID05_Forbidden()
        => Assert.Equal("PAYMENT_SCOPE_FORBIDDEN", await Code(() => Payments(Who.Owner(_company)).RefreshAsync(PlatformCheckout().Intent.PaymentIntentId, default)));

    [Fact, UnitCase("FN-053-02", "UTCID06", "N", Pre = "PENDING intent on platform invoice", Input = "association admin (payer) reads payment status",
        Return = "Status view: intent PENDING; remaining 2,000,000")]
    public async Task FN053_02_UTCID06_Status()
    {
        var view = await Payments(Who.Association(_tenant)).GetAsync(PlatformCheckout().Intent.PaymentIntentId, default);
        Assert.Equal(PaymentIntentStatus.PENDING, view.Intent.Status);
        Assert.Equal(2000000m, view.Invoice.RemainingAmount);
    }

    // FN-053-03 Retry payment when allowed
    [Fact, UnitCase("FN-053-03", "UTCID01", "N", Pre = "Previous intent CANCELLED with no money received", Input = "create payment with a new clientRequestId",
        Return = "New intent PENDING; invoice has 2 intents")]
    public async Task FN053_03_UTCID01_RetryAfterCancel()
    {
        Receiving();
        var invoice = Add(Make.Membership(_tenant, _company));
        var old = Make.Intent(invoice, _channel.PaymentChannelId, PaymentIntentStatus.CANCELLED);
        _ledger.Intents[old.PaymentIntentId] = old;
        var launch = await Payments(Who.Owner(_company)).CreateAsync(invoice.InvoiceId, new CreatePaymentIntent(Guid.NewGuid()), default);
        Assert.Equal(PaymentIntentStatus.PENDING, launch.Intent.Status);
        Assert.Equal(2, _ledger.Intents.Count);
    }

    [Fact, UnitCase("FN-053-03", "UTCID02", "A", Pre = "Previous FAILED intent shows 1,000 VND received at PayOS", Input = "retry payment",
        Return = "No new intent", Exception = "BillingException 409 PAYMENT_REQUIRES_RECONCILIATION")]
    public async Task FN053_03_UTCID02_MoneySeen()
    {
        Receiving();
        var invoice = Add(Make.Membership(_tenant, _company));
        var old = Make.Intent(invoice, _channel.PaymentChannelId, PaymentIntentStatus.FAILED);
        old.ProviderAmountPaid = 1000m;
        _ledger.Intents[old.PaymentIntentId] = old;
        Assert.Equal("PAYMENT_REQUIRES_RECONCILIATION", await Code(() => Payments(Who.Owner(_company)).CreateAsync(invoice.InvoiceId, new CreatePaymentIntent(Guid.NewGuid()), default)));
    }

    [Fact, UnitCase("FN-053-03", "UTCID03", "A", Pre = "clientRequestId R already used for invoice X", Input = "retry invoice Y with the same R",
        Return = "No new intent", Exception = "BillingException 409 PAYMENT_REQUEST_CONFLICT")]
    public async Task FN053_03_UTCID03_RequestReused()
    {
        Receiving();
        var x = Add(Make.Membership(_tenant, _company));
        var used = Make.Intent(x, _channel.PaymentChannelId, PaymentIntentStatus.CANCELLED);
        _ledger.Intents[used.PaymentIntentId] = used;
        var y = Add(Make.Membership(_tenant, _company));
        Assert.Equal("PAYMENT_REQUEST_CONFLICT", await Code(() => Payments(Who.Owner(_company)).CreateAsync(y.InvoiceId, new CreatePaymentIntent(used.ClientRequestId), default)));
    }

    [Fact, UnitCase("FN-053-03", "UTCID04", "A", Pre = "PayOS rejects the new payment link", Input = "retry payment",
        Return = "Intent FAILED; no payment link")]
    public async Task FN053_03_UTCID04_ProviderRejects()
    {
        Receiving();
        _payos.Accept = false;
        var launch = await Payments(Who.Owner(_company)).CreateAsync(Add(Make.Membership(_tenant, _company)).InvoiceId, new CreatePaymentIntent(Guid.NewGuid()), default);
        Assert.Equal(PaymentIntentStatus.FAILED, launch.Intent.Status);
        Assert.Null(launch.PayUrl);
    }

    [Fact, UnitCase("FN-053-03", "UTCID05", "B", Pre = "Invoice due exactly now (dueAt = T0)", Input = "retry payment at T0",
        Return = "No new intent", Exception = "BillingException 409 PAYMENT_DEADLINE_EXPIRED")]
    public async Task FN053_03_UTCID05_DueNow()
    {
        Receiving();
        Assert.Equal("PAYMENT_DEADLINE_EXPIRED", await Code(() => Payments(Who.Owner(_company)).CreateAsync(Add(Make.Membership(_tenant, _company, due: T0)).InvoiceId, new CreatePaymentIntent(Guid.NewGuid()), default)));
    }

    // FN-054-01 Cancel unpaid invoice by receiver
    private static InvoiceAction Version(long? version = 2) => new() { Version = version };

    [Fact, UnitCase("FN-054-01", "UTCID01", "N", Pre = "Association admin of T1 (receiver); ISSUED membership invoice v2 without checkout", Input = "VOID with version 2",
        Return = "Invoice VOID; 1 history row; 1 status event; saved")]
    public async Task FN054_01_UTCID01_AssociationVoids()
    {
        var invoice = Add(Make.Membership(_tenant, _company));
        var view = await Invoices(Who.Association(_tenant)).ActAsync(_tenant, invoice.InvoiceId, InvoiceStatus.VOID, Version(), default);
        Assert.Equal(InvoiceStatus.VOID, view.Status);
        Assert.Single(_ledger.History);
        Assert.Single(_ledger.Events);
    }

    [Fact, UnitCase("FN-054-01", "UTCID02", "N", Pre = "Super admin; ISSUED platform subscription invoice", Input = "VOID with version 2",
        Return = "Invoice VOID")]
    public async Task FN054_01_UTCID02_SuperAdminVoidsPlatform()
        => Assert.Equal(InvoiceStatus.VOID, (await Invoices(Who.SuperAdmin()).ActAsync(_tenant, Add(Make.Platform(_tenant)).InvoiceId, InvoiceStatus.VOID, Version(), default)).Status);

    [Fact, UnitCase("FN-054-01", "UTCID03", "A", Pre = "Super admin; membership invoice received by association T1", Input = "VOID",
        Return = "Not cancelled", Exception = "BillingException 403 INVOICE_RECEIVER_REQUIRED")]
    public async Task FN054_01_UTCID03_SuperAdminNotReceiver()
        => Assert.Equal("INVOICE_RECEIVER_REQUIRED", await Code(() => Invoices(Who.SuperAdmin()).ActAsync(_tenant, Add(Make.Membership(_tenant, _company)).InvoiceId, InvoiceStatus.VOID, Version(), default)));

    [Fact, UnitCase("FN-054-01", "UTCID04", "A", Pre = "Invoice already PAID", Input = "VOID",
        Return = "Not cancelled (not a refund)", Exception = "BillingException INVALID_INVOICE_TRANSITION")]
    public async Task FN054_01_UTCID04_Paid()
        => Assert.Equal("INVALID_INVOICE_TRANSITION", await Code(() => Invoices(Who.Association(_tenant)).ActAsync(_tenant,
            Add(Make.Membership(_tenant, _company, status: InvoiceStatus.PAID)).InvoiceId, InvoiceStatus.VOID, Version(), default)));

    [Fact, UnitCase("FN-054-01", "UTCID05", "A", Pre = "Invoice is at version 2", Input = "VOID with version 1 (stale)",
        Return = "Not cancelled", Exception = "BillingException 409 INVOICE_VERSION_CONFLICT")]
    public async Task FN054_01_UTCID05_StaleVersion()
        => Assert.Equal("INVOICE_VERSION_CONFLICT", await Code(() => Invoices(Who.Association(_tenant)).ActAsync(_tenant, Add(Make.Membership(_tenant, _company)).InvoiceId, InvoiceStatus.VOID, Version(1), default)));

    [Fact, UnitCase("FN-054-01", "UTCID06", "B", Pre = "Association admin of T1", Input = "VOID without version",
        Return = "Not cancelled", Exception = "BillingException 400 INVOICE_VERSION_REQUIRED")]
    public async Task FN054_01_UTCID06_NoVersion()
        => Assert.Equal("INVOICE_VERSION_REQUIRED", await Code(() => Invoices(Who.Association(_tenant)).ActAsync(_tenant, Add(Make.Membership(_tenant, _company)).InvoiceId, InvoiceStatus.VOID, Version(null), default)));

    // FN-054-02 Track cancellation sync to source business
    [Fact, UnitCase("FN-054-02", "UTCID01", "N", Pre = "ISSUED membership invoice for obligation S1", Input = "association admin voids it",
        Return = "Outbox event billing.invoice.status_changed.v1 with sourceId S1, ISSUED -> VOID")]
    public async Task FN054_02_UTCID01_StatusEvent()
    {
        var invoice = Add(Make.Membership(_tenant, _company));
        await Invoices(Who.Association(_tenant)).ActAsync(_tenant, invoice.InvoiceId, InvoiceStatus.VOID, Version(), default);
        var message = Assert.Single(_ledger.Events);
        Assert.Equal(InvoiceEvents.StatusChanged, message.EventType);
        Assert.Contains(invoice.SourceId.ToString(), message.Payload);
        Assert.Contains("\"toStatus\":\"VOID\"", message.Payload);
    }

    [Fact, UnitCase("FN-054-02", "UTCID02", "N", Pre = "Platform invoice with open PayOS checkout (PENDING)", Input = "super admin voids; PayOS cancel returns CANCELLED",
        Return = "Checkout intent CANCELLED; invoice VOID")]
    public async Task FN054_02_UTCID02_ClosesCheckout()
    {
        var (invoice, intent) = PlatformCheckout();
        _payos.Query = o => Make.State(o, 2000000m, "PENDING");
        _payos.Cancel = o => Make.State(o, 2000000m, "CANCELLED");
        await Invoices(Who.SuperAdmin()).ActAsync(_tenant, invoice.InvoiceId, InvoiceStatus.VOID, Version(), default);
        Assert.Equal(PaymentIntentStatus.CANCELLED, intent.Status);
        Assert.Equal(InvoiceStatus.VOID, invoice.Status);
    }

    [Fact, UnitCase("FN-054-02", "UTCID03", "A", Pre = "PayOS reports the open checkout as PAID", Input = "super admin voids",
        Return = "No status event saved", Exception = "BillingException 409 SUBSCRIPTION_PAYMENT_ALREADY_COLLECTED")]
    public async Task FN054_02_UTCID03_AlreadyPaid()
    {
        var (invoice, _) = PlatformCheckout();
        _payos.Query = o => Make.State(o, 2000000m, "PAID", 2000000, "REF009", T0);
        Assert.Equal("SUBSCRIPTION_PAYMENT_ALREADY_COLLECTED", await Code(() => Invoices(Who.SuperAdmin()).ActAsync(_tenant, invoice.InvoiceId, InvoiceStatus.VOID, Version(), default)));
        Assert.Empty(_ledger.Events);
    }

    [Fact, UnitCase("FN-054-02", "UTCID04", "A", Pre = "PayOS still answers PENDING after the cancel call", Input = "super admin voids",
        Return = "No status event saved", Exception = "BillingException 409 SUBSCRIPTION_PAYMENT_CANCELLATION_PENDING")]
    public async Task FN054_02_UTCID04_CancellationPending()
    {
        var (invoice, _) = PlatformCheckout();
        _payos.Query = o => Make.State(o, 2000000m, "PENDING");
        _payos.Cancel = o => Make.State(o, 2000000m, "PENDING");
        Assert.Equal("SUBSCRIPTION_PAYMENT_CANCELLATION_PENDING", await Code(() => Invoices(Who.SuperAdmin()).ActAsync(_tenant, invoice.InvoiceId, InvoiceStatus.VOID, Version(), default)));
        Assert.Empty(_ledger.Events);
    }

    [Fact, UnitCase("FN-054-02", "UTCID05", "N", Pre = "Payer cancelled the only checkout on the PayOS page", Input = "refresh shows CANCELLED, amount paid 0",
        Return = "Intent CANCELLED; invoice VOID by system; status event emitted")]
    public async Task FN054_02_UTCID05_ProviderCancellation()
    {
        var (invoice, intent) = PlatformCheckout();
        _payos.Query = o => Make.State(o, 2000000m, "CANCELLED");
        await Payments(Who.SuperAdmin()).RefreshAsync(intent.PaymentIntentId, default);
        Assert.Equal(PaymentIntentStatus.CANCELLED, intent.Status);
        Assert.Equal(InvoiceStatus.VOID, invoice.Status);
        Assert.Single(_ledger.Events);
    }
}
