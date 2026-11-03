using System.Text;
using System.Text.Json;
using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Application.Features.FinanceWorkspace;
using BizConnect.BillingPayment.Application.Features.FinancialLifecycle;
using BizConnect.BillingPayment.Application.Features.Invoices;
using BizConnect.BillingPayment.Application.Features.MerchantConfiguration;
using BizConnect.BillingPayment.Application.Features.PaymentChannels;
using BizConnect.BillingPayment.Application.Features.Payments;
using BizConnect.BillingPayment.Application.Features.TenantPaymentConfigurations;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;

namespace BizConnect.BillingPayment.UnitTests.Common;

/// <summary>One in-memory ledger behind the invoice, payment and receipt ports, like the shared DbContext.</summary>
public sealed class Ledger : IPaymentStore, IPaymentConfigurationStore, IPaymentSettlementStore, IEventFeeCancellationStore,
    IInvoiceStore, IInvoiceSourceStore, IFinancialStore, IFinancialHistoryStore
{
    public readonly Dictionary<Guid, Invoice> Invoices = new();
    public readonly Dictionary<Guid, PaymentIntent> Intents = new();
    public readonly Dictionary<Guid, PaymentChannel> Channels = new();
    public readonly Dictionary<Guid, TenantPaymentConfiguration> Configurations = new();
    public readonly List<PaymentTransaction> Transactions = new();
    public readonly List<PaymentAllocation> Allocations = new();
    public readonly List<Receipt> Receipts = new();
    public readonly List<InvoiceStatusHistory> History = new();
    public readonly List<OutboxMessage> Events = new();
    public readonly List<InvoiceLine> Lines = new();
    public readonly List<ChargeRule> Rules = new();
    public InvoiceQuery? LastQuery;

    public Invoice Add(Invoice invoice) { Invoices[invoice.InvoiceId] = invoice; return invoice; }
    public PaymentIntent Add(PaymentIntent intent) { Intents[intent.PaymentIntentId] = intent; return intent; }

    // Payments
    public Task<T> InRequestAsync<T>(Guid key, Func<Task<T>> action, CancellationToken ct) => action();
    public Task LockInvoiceAsync(Guid id, CancellationToken ct) => Task.CompletedTask;
    public Task LockProviderTransactionAsync(string id, CancellationToken ct) => Task.CompletedTask;
    public Task<Invoice?> InvoiceAsync(Guid id, CancellationToken ct) => Task.FromResult(Invoices.GetValueOrDefault(id));
    public Task<IReadOnlyList<Invoice>> EventFeeInvoicesAsync(Guid tenant, IReadOnlyList<Guid> registrations, CancellationToken ct) => Task.FromResult<IReadOnlyList<Invoice>>([]);
    public Task<IReadOnlyList<PaymentIntent>> InvoiceIntentsAsync(Guid invoice, CancellationToken ct) => Task.FromResult<IReadOnlyList<PaymentIntent>>(Intents.Values.Where(i => i.InvoiceId == invoice).ToList());
    public Task<PaymentIntent?> ByRequestAsync(Guid id, CancellationToken ct) => Task.FromResult(Intents.Values.FirstOrDefault(i => i.ClientRequestId == id));
    public Task<PaymentIntent?> IntentAsync(Guid id, CancellationToken ct) => Task.FromResult(Intents.GetValueOrDefault(id));
    public Task<PaymentIntent?> ByOrderAsync(string order, CancellationToken ct) => Task.FromResult(Intents.Values.FirstOrDefault(i => i.ProviderReference == order));
    public Task<PaymentChannel?> ChannelAsync(CancellationToken ct) => Task.FromResult(Channels.Values.FirstOrDefault(c => c.Status == ActiveStatus.ACTIVE));
    public Task<PaymentChannel?> ChannelByIdAsync(Guid id, CancellationToken ct) => Task.FromResult(Channels.GetValueOrDefault(id));
    public Task<TenantPaymentConfiguration?> ConfigurationAsync(Guid id, CancellationToken ct) => Task.FromResult(Configurations.GetValueOrDefault(id));
    public Task<IReadOnlyList<TenantPaymentConfiguration>> DefaultsForTenantAsync(Guid tenant, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<TenantPaymentConfiguration>>(Configurations.Values.Where(c => c.TenantId == tenant && c.IsDefault).ToArray());
    public Task<PaymentTransaction?> TransactionAsync(string providerId, CancellationToken ct) => Task.FromResult(Transactions.FirstOrDefault(t => t.ProviderTransactionId == providerId));
    public Task<PaymentWebhookEvent?> WebhookAsync(PaymentProvider provider, string eventId, CancellationToken ct) => Task.FromResult<PaymentWebhookEvent?>(null);
    public Task<decimal> AllocatedAsync(Guid invoice, CancellationToken ct) => Task.FromResult(Allocations.Where(a => a.InvoiceId == invoice).Sum(a => a.AllocatedAmount));
    public Task<Receipt?> ReceiptByTransactionAsync(Guid transactionId, CancellationToken ct) => Task.FromResult(Receipts.FirstOrDefault(r => r.PaymentTransactionId == transactionId));
    public void AddReceipt(Receipt receipt) => Receipts.Add(receipt);
    public void AddIntent(PaymentIntent intent) => Intents[intent.PaymentIntentId] = intent;
    public void AddTransaction(PaymentTransaction transaction, PaymentAllocation allocation) { Transactions.Add(transaction); Allocations.Add(allocation); }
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
        var rows = Invoices.Values.Where(i => (authorizedTenant is null || i.TenantId == authorizedTenant) && (query.PayerId is null || i.PayerId == query.PayerId)).ToList();
        return Task.FromResult(new Page<Invoice>(rows, query.Page, query.PageSize, rows.Count));
    }
    public Task<IReadOnlyList<InvoiceLine>> LinesAsync(Guid id, CancellationToken ct) => Task.FromResult<IReadOnlyList<InvoiceLine>>(Lines.Where(l => l.InvoiceId == id).ToList());
    public Task<IReadOnlyList<InvoiceStatusHistory>> HistoryAsync(Guid id, CancellationToken ct) => Task.FromResult<IReadOnlyList<InvoiceStatusHistory>>(History.Where(h => h.InvoiceId == id).ToList());
    public Task<IReadOnlyList<ChargeRule>> EffectiveMembershipRulesAsync(Guid tenant, Guid package, DateTimeOffset now, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<ChargeRule>>(Rules.Where(r => r.TenantId == tenant && r.ChargeType == ChargeType.MEMBERSHIP_FEE && r.SourceRefId == package).ToList());
    public Task<IReadOnlyList<ChargeRule>> EffectiveEventRulesAsync(Guid tenant, Guid eventId, DateTimeOffset now, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<ChargeRule>>(Rules.Where(r => r.TenantId == tenant && r.ChargeType == ChargeType.EVENT_FEE && r.SourceRefId == eventId).ToList());
    public void AddInvoice(Invoice invoice, IReadOnlyList<InvoiceLine> lines, InvoiceStatusHistory initial) { Invoices[invoice.InvoiceId] = invoice; Lines.AddRange(lines); History.Add(initial); }
    public void AddHistory(InvoiceStatusHistory history) => History.Add(history);
    public void AddEvent(OutboxMessage message) => Events.Add(message);

    // Receipts and history
    public Task<PaymentTransaction?> TransactionAsync(Guid id, CancellationToken ct) => Task.FromResult(Transactions.FirstOrDefault(t => t.PaymentTransactionId == id));
    public Task<Page<PaymentTransaction>> TransactionsAsync(Guid invoiceId, int page, int size, CancellationToken ct) => Task.FromResult(new Page<PaymentTransaction>([], page, size, 0));
    public Task<IReadOnlyList<PaymentAttemptView>> PaymentAttemptsAsync(Guid invoiceId, CancellationToken ct) => Task.FromResult<IReadOnlyList<PaymentAttemptView>>([]);
    public Task<Receipt?> ReceiptAsync(Guid id, CancellationToken ct) => Task.FromResult(Receipts.FirstOrDefault(r => r.ReceiptId == id));
    public Task<IReadOnlyList<Receipt>> ReceiptsAsync(Guid invoice, CancellationToken ct) => Task.FromResult<IReadOnlyList<Receipt>>(Receipts.Where(r => r.InvoiceId == invoice).ToList());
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
    public bool Accept { get; set; } = true;
    public bool Signed { get; set; } = true;
    public Func<long, PayOsPaymentState>? Query { get; set; }
    public Func<long, PayOsPaymentState>? Cancel { get; set; }
    public readonly List<PayOsOrder> Created = new();

    public Task<PayOsCreateResult> CreateAsync(PayOsDestination destination, PayOsOrder order, CancellationToken ct)
    {
        Created.Add(order);
        return Task.FromResult(new PayOsCreateResult(Accept, Accept ? "https://pay.payos.vn/web/" + order.OrderCode : null));
    }
    public Task<PayOsPaymentState> QueryAsync(PayOsDestination destination, long orderCode, CancellationToken ct) => Task.FromResult(Query!(orderCode));
    public Task<PayOsPaymentState> CancelAsync(PayOsDestination destination, long orderCode, CancellationToken ct) => Task.FromResult(Cancel!(orderCode));
    public Task<bool> VerifyWebhookAsync(PayOsDestination destination, JsonElement data, string signature, CancellationToken ct) => Task.FromResult(Signed);
}

public sealed class OpenActivity : IPaymentActivityGuard
{
    public Task EnsureAsync(Invoice invoice, CancellationToken ct) => Task.CompletedTask;
}

/// <summary>Saved merchant credentials; Find can be pointed at one credential.</summary>
public sealed class MerchantSource : IMerchantCredentialSource
{
    public MerchantCredential? Credential { get; set; }
    public Task<MerchantCredential?> CurrentPlatformAsync(PaymentProvider provider, CancellationToken ct) => Task.FromResult<MerchantCredential?>(null);
    public Task<MerchantCredential?> FindAsync(Guid id, CancellationToken ct) => Task.FromResult(Credential?.MerchantCredentialId == id ? Credential : null);
    public Task<PayOsCredentials?> PayOsAsync(string reference, CancellationToken ct) => Task.FromResult<PayOsCredentials?>(null);
    public Task AuthorizeLegacyTenantAsync(string reference, PaymentProvider provider, Guid tenantId, CancellationToken ct) => Task.CompletedTask;
}

public sealed class MerchantStore : IMerchantStore, IMerchantReceivingStore
{
    public readonly Dictionary<Guid, PaymentChannel> Channels = new();
    public readonly List<MerchantCredential> Credentials = new();
    public readonly List<TenantPaymentConfiguration> Configurations = new();

    public Task<T> InScopeTransactionAsync<T>(Guid scopeId, Func<Task<T>> action, CancellationToken ct) => action();
    public Task<PaymentChannel?> ChannelAsync(Guid id, CancellationToken ct) => Task.FromResult(Channels.GetValueOrDefault(id));
    public Task<MerchantCredential?> CurrentAsync(string scopeType, Guid scopeId, Guid channelId, CancellationToken ct) =>
        Task.FromResult(Credentials.FirstOrDefault(c => c.IsCurrent && c.ScopeType == scopeType && c.ScopeId == scopeId && c.PaymentChannelId == channelId));
    public Task<MerchantCredential?> CurrentPlatformAsync(PaymentProvider provider, CancellationToken ct) => Task.FromResult(Credentials.FirstOrDefault(c => c.IsCurrent && c.ScopeType == "PLATFORM"));
    public Task<bool> SharedAsync(PaymentProvider provider, string merchant, string scopeType, Guid scopeId, CancellationToken ct) =>
        Task.FromResult(Credentials.Any(c => c.IsCurrent && c.MerchantId == merchant && c.ScopeId != scopeId));
    public Task<MerchantCredential?> FindAsync(Guid id, CancellationToken ct) => Task.FromResult(Credentials.FirstOrDefault(c => c.MerchantCredentialId == id));
    public Task<TenantPaymentConfiguration?> ConfigurationAsync(Guid id, Guid tenant, CancellationToken ct) =>
        Task.FromResult(Configurations.FirstOrDefault(c => c.TenantPaymentConfigurationId == id && c.TenantId == tenant));
    public Task<TenantPaymentConfiguration?> DefaultForTenantAsync(Guid tenant, CancellationToken ct) => Task.FromResult(Configurations.FirstOrDefault(c => c.TenantId == tenant && c.IsDefault));
    public void Add(MerchantCredential credential) => Credentials.Add(credential);
    public void Add(TenantPaymentConfiguration configuration) => Configurations.Add(configuration);
    public Task SaveAsync(CancellationToken ct) => Task.CompletedTask;
}

/// <summary>Reversible cipher: the "ciphertext" is the readable key pair.</summary>
public sealed class FakeCipher : IMerchantCipher
{
    public ProtectedMerchantCredential Protect(MerchantSecrets secrets, MerchantCredential binding) => new(Encoding.UTF8.GetBytes(secrets.ApiKey + "|" + secrets.ChecksumKey), "test-v1");
    public MerchantSecrets Unprotect(MerchantCredential binding)
    {
        var parts = Encoding.UTF8.GetString(binding.CredentialCiphertext).Split('|');
        return new MerchantSecrets { ApiKey = parts[0], ChecksumKey = parts[1] };
    }
}

/// <summary>Association receiving accounts and the platform's payment channels.</summary>
public sealed class ConfigurationStore : ITenantPaymentConfigurationStore, IReceivingChannelStore
{
    public readonly Dictionary<Guid, PaymentChannel> Channels = new();
    public readonly List<TenantPaymentConfiguration> Configurations = new();

    public Task<T> InTenantTransactionAsync<T>(Guid tenantId, Func<Task<T>> operation, CancellationToken ct) => operation();
    public Task<TenantPaymentConfiguration?> ConfigurationAsync(Guid id, Guid tenantId, CancellationToken ct) =>
        Task.FromResult(Configurations.FirstOrDefault(c => c.TenantPaymentConfigurationId == id && c.TenantId == tenantId));
    public Task<Page<TenantPaymentConfiguration>> ConfigurationsAsync(Guid tenantId, ActiveStatus? status, int page, int size, CancellationToken ct)
    {
        var rows = Configurations.Where(c => c.TenantId == tenantId && (status is null || c.Status == status)).ToList();
        return Task.FromResult(new Page<TenantPaymentConfiguration>(rows, page, size, rows.Count));
    }
    public Task<IReadOnlyList<TenantPaymentConfiguration>> DefaultsAsync(Guid tenantId, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<TenantPaymentConfiguration>>(Configurations.Where(c => c.TenantId == tenantId && c.IsDefault).ToList());
    public void AddConfiguration(TenantPaymentConfiguration configuration) => Configurations.Add(configuration);
    public Task SaveAsync(CancellationToken ct) => Task.CompletedTask;
    public Task<PaymentChannel?> CanonicalChannelAsync(CancellationToken ct) => Task.FromResult(Channels.Values.FirstOrDefault());
    public Task<IReadOnlyList<PaymentChannel>> ChannelsAsync(CancellationToken ct) => Task.FromResult<IReadOnlyList<PaymentChannel>>(Channels.Values.ToList());
    public Task<PaymentChannel?> ChannelByIdAsync(Guid id, CancellationToken ct) => Task.FromResult(Channels.GetValueOrDefault(id));
}

/// <summary>Platform channel list used by Super Admin activation.</summary>
public sealed class ChannelAdminStore(params PaymentChannel[] channels) : IPaymentChannelAdministrationStore
{
    public Task<IReadOnlyList<PaymentChannel>> ListAsync(CancellationToken ct) => Task.FromResult<IReadOnlyList<PaymentChannel>>(channels);
    public Task<T> InGlobalTransactionAsync<T>(Func<Task<T>> action, CancellationToken ct) => action();
    public Task SaveAsync(CancellationToken ct) => Task.CompletedTask;
}

/// <summary>PayOS merchant readiness check; fails with the given code when set.</summary>
public sealed class Readiness(string? failure = null) : IMerchantReadiness
{
    public Task PlatformAsync(PaymentProvider provider, CancellationToken ct) => Check();
    public Task TenantAsync(TenantPaymentConfiguration configuration, PaymentProvider provider, CancellationToken ct) => Check();
    private Task Check() => failure is null ? Task.CompletedTask : throw new BillingException(422, failure);
}

public sealed class FinanceStore : IFinanceWorkspaceStore
{
    public FinanceInvoiceFilter? LastFilter;
    public readonly Dictionary<Guid, FinanceInvoiceDetail> Details = new();

    public Task<FinanceInvoicePage> ListAsync(FinanceInvoiceFilter filter, FinanceProjection projection, CancellationToken ct)
    {
        LastFilter = filter;
        return Task.FromResult(new FinanceInvoicePage([], filter.Page, filter.PageSize, 0, new FinanceSummary(0, 0, 0, 0, 0, 0),
            new Page<FinanceTransactionView>([], filter.UnlinkedPage, filter.PageSize, 0)));
    }
    public Task<FinanceInvoiceDetail?> DetailAsync(Guid invoiceId, int attemptPage, int transactionPage, int pageSize, FinanceProjection projection, CancellationToken ct) =>
        Task.FromResult(Details.GetValueOrDefault(invoiceId));
}

/// <summary>An association's charge rules (fee price periods).</summary>
public sealed class ChargeRuleStore : Application.Features.ChargeRules.IChargeRuleStore
{
    public readonly List<ChargeRule> Rules = new();

    public Task<T> InTenantTransactionAsync<T>(Guid tenantId, Func<Task<T>> operation, CancellationToken ct) => operation();
    public Task<ChargeRule?> RuleAsync(Guid id, Guid tenantId, CancellationToken ct) => Task.FromResult(Rules.FirstOrDefault(r => r.ChargeRuleId == id && r.TenantId == tenantId));
    public Task<IReadOnlyList<ChargeRule>> RuleFamilyAsync(Guid tenantId, ChargeType type, Guid source, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<ChargeRule>>(Rules.Where(r => r.TenantId == tenantId && r.ChargeType == type && r.SourceRefId == source).ToList());
    public Task<Page<ChargeRule>> RulesAsync(Guid tenantId, ChargeType? type, Guid? source, ActiveStatus? status, DateTimeOffset? effectiveAt, int page, int size, CancellationToken ct)
    {
        var rows = Rules.Where(r => r.TenantId == tenantId && (type is null || r.ChargeType == type) && (status is null || r.Status == status)).ToList();
        return Task.FromResult(new Page<ChargeRule>(rows, page, size, rows.Count));
    }
    public void AddRule(ChargeRule rule) => Rules.Add(rule);
    public Task SaveAsync(CancellationToken ct) => Task.CompletedTask;
}
