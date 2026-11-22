using System.Text;
using System.Text.Json;
using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Application.Features.FinanceWorkspace;
using BizConnect.BillingPayment.Application.Features.FinancialLifecycle;
using BizConnect.BillingPayment.Application.Features.Invoices;
using BizConnect.BillingPayment.Application.Features.Payments;
using BizConnect.BillingPayment.Application.Features.PayoutAccounts;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;

namespace BizConnect.BillingPayment.UnitTests.Common;

/// <summary>One in-memory ledger behind the invoice, payment and receipt ports, like the shared DbContext.</summary>
public sealed class Ledger : IPaymentStore, IPaymentConfigurationStore, IPaymentSettlementStore, IEventFeeCancellationStore,
    IInvoiceStore, IInvoiceSourceStore, IFinancialStore, IFinancialHistoryStore
{
    public readonly Dictionary<Guid, Invoice> Invoices = new();
    public readonly Dictionary<Guid, PaymentIntent> Intents = new();
    public readonly List<PayoutAccount> Accounts = new();
    public readonly List<PaymentTransaction> Transactions = new();
    public readonly List<Receipt> Receipts = new();
    public readonly List<InvoiceStatusHistory> History = new();
    public readonly List<OutboxMessage> Events = new();
    public InvoiceQuery? LastQuery;

    public Invoice Add(Invoice invoice) { Invoices[invoice.InvoiceId] = invoice; return invoice; }
    public PaymentIntent Add(PaymentIntent intent) { Intents[intent.PaymentIntentId] = intent; return intent; }

    // Payments
    public int TransactionDepth { get; private set; }
    public async Task<T> InRequestAsync<T>(Guid key, Func<Task<T>> action, CancellationToken ct)
    {
        TransactionDepth++;
        try { return await action(); }
        finally { TransactionDepth--; }
    }
    public Task LockInvoiceAsync(Guid id, CancellationToken ct) => Task.CompletedTask;
    public Task LockProviderTransactionAsync(string id, CancellationToken ct) => Task.CompletedTask;
    public Task<Invoice?> InvoiceAsync(Guid id, CancellationToken ct) => Task.FromResult(Invoices.GetValueOrDefault(id));
    public Task<IReadOnlyList<Invoice>> EventFeeInvoicesAsync(Guid tenant, IReadOnlyList<Guid> registrations, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<Invoice>>(Invoices.Values.Where(i => i.SourceType == InvoiceSourceType.EVENT_FEE && i.TenantId == tenant && registrations.Contains(i.SourceId)).ToList());
    public Task<IReadOnlyList<PaymentIntent>> InvoiceIntentsAsync(Guid invoice, CancellationToken ct) => Task.FromResult<IReadOnlyList<PaymentIntent>>(Intents.Values.Where(i => i.InvoiceId == invoice).ToList());
    public Task<PaymentIntent?> ByRequestAsync(Guid id, CancellationToken ct) => Task.FromResult(Intents.Values.FirstOrDefault(i => i.ClientRequestId == id));
    public Task<PaymentIntent?> IntentAsync(Guid id, CancellationToken ct) => Task.FromResult(Intents.GetValueOrDefault(id));
    public Task<PaymentIntent?> ByOrderAsync(string order, CancellationToken ct) => Task.FromResult(Intents.Values.FirstOrDefault(i => i.ProviderReference == order));
    public Task<PayoutAccount?> ActiveAccountAsync(Guid? tenant, CancellationToken ct) =>
        Task.FromResult(Accounts.FirstOrDefault(a => a.TenantId == tenant && a.Status == ActiveStatus.ACTIVE));
    public Task<PaymentTransaction?> TransactionAsync(string providerId, CancellationToken ct) => Task.FromResult(Transactions.FirstOrDefault(t => t.ProviderTransactionId == providerId));
    public Task<PaymentWebhookEvent?> WebhookAsync(PaymentProvider provider, string eventId, CancellationToken ct) => Task.FromResult<PaymentWebhookEvent?>(null);
    public Task<decimal> ReceivedAsync(Guid invoice, CancellationToken ct) => Task.FromResult(Transactions.Where(t => t.InvoiceId == invoice && t.TransactionType == TransactionType.PAYMENT && t.Status == PaymentTransactionStatus.SUCCEEDED).Sum(t => t.Amount));
    public Task<Receipt?> ReceiptByTransactionAsync(Guid transactionId, CancellationToken ct) => Task.FromResult(Receipts.FirstOrDefault(r => r.PaymentTransactionId == transactionId));
    public void AddReceipt(Receipt receipt) => Receipts.Add(receipt);
    public void AddIntent(PaymentIntent intent) => Intents[intent.PaymentIntentId] = intent;
    public void AddTransaction(PaymentTransaction transaction) => Transactions.Add(transaction);
    public void AddWebhook(PaymentWebhookEvent webhook) { }
    public void AddTransition(InvoiceStatusHistory history, OutboxMessage outgoing) { History.Add(history); Events.Add(outgoing); }
    public Task SaveAsync(CancellationToken ct) => Task.CompletedTask;

    // Invoices
    public Task<T> InSourceTransactionAsync<T>(InvoiceSourceType type, Guid source, Guid tenant, Func<Task<T>> operation, CancellationToken ct) => operation();
    public Task<T> InInvoiceTransactionAsync<T>(Guid id, Func<Task<T>> operation, CancellationToken ct) => operation();
    public Task<IReadOnlyList<Invoice>> BySourceAsync(InvoiceSourceType type, Guid source, Guid? tenant, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<Invoice>>(Invoices.Values.Where(i => i.SourceType == type && i.SourceId == source && (tenant is null || i.TenantId == tenant)).ToList());
    public Task<Invoice?> ByIdAsync(Guid id, Guid? tenant, CancellationToken ct) => Task.FromResult(Invoices.TryGetValue(id, out var i) && (tenant is null || i.TenantId == tenant) ? i : null);
    public Task<Page<Invoice>> ListAsync(InvoiceQuery query, Guid? authorizedTenant, CancellationToken ct)
    {
        LastQuery = query;
        var rows = Invoices.Values.Where(i => (authorizedTenant is null || i.TenantId == authorizedTenant) && (query.PayerId is null || i.PayerId == query.PayerId) && (query.SourceType is null || i.SourceType == query.SourceType)).ToList();
        return Task.FromResult(new Page<Invoice>(rows, query.Page, query.PageSize, rows.Count));
    }
    public Task<IReadOnlyList<InvoiceStatusHistory>> HistoryAsync(Guid id, CancellationToken ct) => Task.FromResult<IReadOnlyList<InvoiceStatusHistory>>(History.Where(h => h.InvoiceId == id).ToList());
    public void AddInvoice(Invoice invoice, InvoiceStatusHistory initial) { Invoices[invoice.InvoiceId] = invoice; History.Add(initial); }
    public void AddHistory(InvoiceStatusHistory history) => History.Add(history);
    public void AddEvent(OutboxMessage message) => Events.Add(message);

    // Receipts and history
    public Task<PaymentTransaction?> TransactionAsync(Guid id, CancellationToken ct) => Task.FromResult(Transactions.FirstOrDefault(t => t.PaymentTransactionId == id));
    public readonly Dictionary<Guid, IReadOnlyList<PaymentAttemptView>> Attempts = new();
    public Task<IReadOnlyList<PaymentAttemptView>> PaymentAttemptsAsync(Guid invoiceId, CancellationToken ct) => Task.FromResult(Attempts.GetValueOrDefault(invoiceId) ?? []);
    public Task<Receipt?> InvoiceReceiptAsync(Guid invoiceId, CancellationToken ct) => Task.FromResult(Receipts.FirstOrDefault(r => r.InvoiceId == invoiceId));
    public void Add(object entity) { if (entity is Receipt r) Receipts.Add(r); }
}

public sealed class PayOsRuntime : IPayOsRuntime
{
    public static readonly PayOsDestination Platform = new("PLATFORM-CLIENT", "vault://payos/platform", new Uri("https://api-merchant.payos.vn"),
        new Uri("https://bizconnect.vn/pay/return"), new Uri("https://bizconnect.vn/pay/cancel"));
    public Task<PayOsDestination> PlatformAsync(CancellationToken ct) => Task.FromResult(Platform);
    public Task<PayOsDestination> DestinationAsync(string clientId, string reference, CancellationToken ct) => Task.FromResult(Platform with { ClientId = clientId, SecretReference = reference });
}

/// <summary>Scripted PayOS: answers query/cancel with the configured state and records created orders.</summary>
public sealed class PayOs : IPayOsClient
{
    public Action? Creating;
    public bool Accept { get; set; } = true;
    public bool Signed { get; set; } = true;
    public Func<long, PayOsPaymentState>? Query { get; set; }
    public Func<long, PayOsPaymentState>? Cancel { get; set; }
    public readonly List<PayOsOrder> Created = new();
    /// <summary>Bank account PayOS reports with each new checkout; null when the response leaves it out.</summary>
    public PayOsBankAccount? Bank { get; set; }

    public Task<PayOsCreateResult> CreateAsync(PayOsDestination destination, PayOsOrder order, CancellationToken ct)
    {
        Creating?.Invoke();
        Created.Add(order);
        return Task.FromResult(new PayOsCreateResult(Accept, Accept ? "https://pay.payos.vn/web/" + order.OrderCode : null, Bank: Bank));
    }
    public Task<PayOsPaymentState> QueryAsync(PayOsDestination destination, long orderCode, CancellationToken ct) => Task.FromResult(Query!(orderCode));
    public Task<PayOsPaymentState> CancelAsync(PayOsDestination destination, long orderCode, CancellationToken ct) => Task.FromResult(Cancel!(orderCode));
    public Task<bool> VerifyWebhookAsync(PayOsDestination destination, JsonElement data, string signature, CancellationToken ct) => Task.FromResult(Signed);
}

public sealed class OpenActivity : IPaymentActivityGuard
{
    public Task EnsureAsync(Invoice invoice, CancellationToken ct) => Task.CompletedTask;
}

/// <summary>Payout accounts by id, for resolving the account bound to a checkout.</summary>
public sealed class PayoutSource(Ledger ledger) : IPayoutAccountSource
{
    public Task<PayoutAccount?> CurrentPlatformAsync(CancellationToken ct) => ledger.ActiveAccountAsync(null, ct);
    public Task<PayoutAccount?> FindAsync(Guid id, CancellationToken ct) => Task.FromResult(ledger.Accounts.FirstOrDefault(a => a.PayoutAccountId == id));
    public Task<PayOsCredentials?> PayOsAsync(string reference, CancellationToken ct) => Task.FromResult<PayOsCredentials?>(null);
}

/// <summary>Payout accounts of the platform (tenant null) and of associations.</summary>
public sealed class PayoutStore : IPayoutAccountStore
{
    public readonly List<PayoutAccount> Accounts = new();

    public Task<T> InScopeTransactionAsync<T>(Guid? tenant, Func<Task<T>> action, CancellationToken ct) => action();
    public Task<PayoutAccount?> LatestAsync(Guid? tenant, CancellationToken ct) =>
        Task.FromResult(Newest(Accounts.Where(a => a.TenantId == tenant)).FirstOrDefault());
    public Task<IReadOnlyList<PayoutAccount>> ListAsync(Guid? tenant, PayoutReviewStatus? status, int limit, CancellationToken ct, bool everyTenant = false) =>
        Task.FromResult<IReadOnlyList<PayoutAccount>>(Newest(Accounts.Where(a => (everyTenant ? a.TenantId != null : a.TenantId == tenant) && (status is null || a.ReviewStatus == status))).Take(limit).ToArray());
    // Same clock in tests: the later insert is the newer row.
    private IEnumerable<PayoutAccount> Newest(IEnumerable<PayoutAccount> rows) => rows.OrderByDescending(a => a.CreatedAt).ThenByDescending(Accounts.IndexOf);
    public Task<PayoutAccount?> ActiveAsync(Guid? tenant, CancellationToken ct) =>
        Task.FromResult(Accounts.FirstOrDefault(a => a.TenantId == tenant && a.Status == ActiveStatus.ACTIVE));
    public Task<PayoutAccount?> FindAsync(Guid id, CancellationToken ct) => Task.FromResult(Accounts.FirstOrDefault(a => a.PayoutAccountId == id));
    public Task<PayoutAccount?> TrackedAsync(Guid id, CancellationToken ct) => FindAsync(id, ct);
    public void Add(PayoutAccount account) => Accounts.Add(account);
    public readonly List<OutboxMessage> Events = new();
    public void AddEvent(OutboxMessage message) => Events.Add(message);
    public Task SaveAsync(CancellationToken ct) => Task.CompletedTask;
}

/// <summary>Reversible cipher: the "ciphertext" is the readable key pair.</summary>
public sealed class FakeCipher : IMerchantCipher
{
    public ProtectedMerchantKeys Protect(MerchantSecrets secrets, PayoutAccount binding) => new(Encoding.UTF8.GetBytes(secrets.ApiKey + "|" + secrets.ChecksumKey), "test-v1");
    public MerchantSecrets Unprotect(PayoutAccount binding)
    {
        var parts = Encoding.UTF8.GetString(binding.CredentialCiphertext).Split('|');
        return new MerchantSecrets { ApiKey = parts[0], ChecksumKey = parts[1] };
    }
}

/// <summary>PayOS account check: reports a fixed bank account, or fails like PayOS with wrong keys.</summary>
public sealed class FakeProbe : IPayOsAccountProbe
{
    public PayOsBankAccount Bank { get; set; } = new("970436", "0123456789", "HIEP HOI DOANH NGHIEP");
    public string? Failure { get; set; }
    public int Calls { get; private set; }
    public Task<PayOsBankAccount> ProbeAsync(string merchantId, MerchantSecrets keys, CancellationToken ct)
    {
        Calls++;
        return Failure is { } code ? throw new BillingException(422, code) : Task.FromResult(Bank);
    }
}

/// <summary>IAM step-up proof: "ok" passes for any account and purpose, anything else fails.</summary>
public sealed class FakeStepUp : IStepUpVerifier
{
    public List<(Guid Account, string Purpose)> Checked { get; } = new();
    public Task<bool> VerifyAsync(string? proof, Guid accountId, string purpose, CancellationToken ct)
    {
        Checked.Add((accountId, purpose));
        return Task.FromResult(proof == "ok");
    }
}

/// <summary>Records webhook registrations instead of calling PayOS.</summary>
public sealed class FakeWebhooks : IWebhookRegistrar
{
    public int Calls { get; private set; }
    public Task<string> RegisterAsync(PaymentProvider provider, string merchant, MerchantSecrets keys, CancellationToken ct) { Calls++; return Task.FromResult(WebhookRegistration.Registered); }
}

public sealed class FinanceStore : IFinanceWorkspaceStore
{
    public FinanceInvoiceFilter? LastFilter;
    public readonly Dictionary<Guid, FinanceInvoiceDetail> Details = new();

    public Task<FinanceInvoicePage> ListAsync(FinanceInvoiceFilter filter, CancellationToken ct)
    {
        LastFilter = filter;
        return Task.FromResult(new FinanceInvoicePage([], filter.Page, filter.PageSize, 0, new FinanceSummary(0, 0, 0, 0, 0, 0),
            new Page<FinanceTransactionView>([], filter.UnlinkedPage, filter.PageSize, 0)));
    }
    public Task<FinanceInvoiceDetail?> DetailAsync(Guid invoiceId, CancellationToken ct) =>
        Task.FromResult(Details.GetValueOrDefault(invoiceId));
}
