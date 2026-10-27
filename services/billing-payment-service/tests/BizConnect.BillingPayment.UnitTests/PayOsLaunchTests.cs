using System.Text.Json;
using BizConnect.BillingPayment.Application.Configuration;
using BizConnect.BillingPayment.Application.Payments;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using Xunit;

namespace BizConnect.BillingPayment.UnitTests;
public sealed class PayOsLaunchTests
{
    [Fact]
    public async Task DifferentRequestForSameInvoiceReusesOpenCheckoutAndItsIdentity()
    {
        var store = new Store(); store.Invoice.PayeeId = store.Invoice.TenantId;
        var actor = new BillingActor(); actor.SetVerifiedIdentity(new(Guid.NewGuid(), "BUSINESS_OWNER", "SYSTEM", "COMPANY", store.Invoice.PayerId));
        var payos = new PayOs(); var service = new PaymentService(store, actor, payos, payos, TimeProvider.System, activity: store);
        var first = await service.CreateAsync(store.Invoice.InvoiceId, new(Guid.NewGuid()), default);
        var retry = await service.CreateAsync(store.Invoice.InvoiceId, new(Guid.NewGuid()), default);
        Assert.Equal(first.Intent.PaymentIntentId, retry.Intent.PaymentIntentId);
        Assert.Equal(first.Intent.ClientRequestId, retry.Intent.ClientRequestId);
        Assert.Equal(first.PayUrl, retry.PayUrl); Assert.Equal(1, payos.Creates);
    }
    [Fact]
    public async Task EveryCheckoutExpiresWithItsInvoiceAndReturnsToTheRequestedPage()
    {
        var store = new Store(); store.Invoice.PayeeId = store.Invoice.TenantId;
        store.Invoice.SourceType = InvoiceSourceType.MEMBERSHIP_FEE; store.Invoice.DueAt = DateTimeOffset.UtcNow.AddDays(5);
        var actor = new BillingActor(); actor.SetVerifiedIdentity(new(Guid.NewGuid(), "BUSINESS_OWNER", "SYSTEM", "COMPANY", store.Invoice.PayerId));
        var payos = new PayOs(); var service = new PaymentService(store, actor, payos, payos, TimeProvider.System, activity: store);
        Assert.Equal("INVALID_RETURN_PATH", (await Assert.ThrowsAsync<BillingException>(() =>
            service.CreateAsync(store.Invoice.InvoiceId, new(Guid.NewGuid(), ReturnPath: "//evil.example/business/"), default))).Code);
        Assert.Equal(400, (await Assert.ThrowsAsync<BillingException>(() =>
            service.CreateAsync(store.Invoice.InvoiceId, new(Guid.NewGuid(), ReturnPath: "/admin/billing"), default))).Status);
        var launch = await service.CreateAsync(store.Invoice.InvoiceId, new(Guid.NewGuid(), ReturnPath: "/business/payments/membership/m1"), default);
        Assert.Equal(store.Invoice.DueAt!.Value.ToUnixTimeSeconds(), payos.Order!.ExpiresAt!.Value.ToUnixTimeSeconds());
        Assert.Equal(payos.Order.ExpiresAt, store.Intent!.ExpiresAt);
        Assert.Contains("returnPath=%2Fbusiness%2Fpayments%2Fmembership%2Fm1", payos.Destination!.ReturnUrl.Query);
        Assert.Contains("returnPath=%2Fbusiness%2Fpayments%2Fmembership%2Fm1", payos.Destination.CancelUrl.Query);
        var status = await service.GetAsync(launch.Intent.PaymentIntentId, default);
        Assert.Equal(InvoiceSourceType.MEMBERSHIP_FEE, status.Invoice.SourceType);
        Assert.Equal(store.Invoice.SourceId, status.Invoice.SourceId); Assert.Equal(store.Invoice.TenantId, status.Invoice.TenantId);
    }


    [Fact]
    public async Task TenantWithoutSelectedMerchantDoesNotUsePlatformCredentials()
    {
        var store = new Store { ForbidPlatformLookup = true, HasTenantDefault = false };
        store.Invoice.PayeeId = store.Invoice.TenantId;
        var actor = new BillingActor(); actor.SetVerifiedIdentity(new(Guid.NewGuid(),"BUSINESS_OWNER","SYSTEM","COMPANY",store.Invoice.PayerId));
        var payos = new PayOs();
        var service = new PaymentService(store,actor,payos,payos,TimeProvider.System, activity: store);
        var error = await Assert.ThrowsAsync<BillingException>(() => service.CreateAsync(store.Invoice.InvoiceId,new(Guid.NewGuid()),default));
        Assert.Equal("TENANT_PAYMENT_CONFIGURATION_NOT_AVAILABLE",error.Code);
        Assert.Null(store.Intent); Assert.Equal(0,payos.Creates);
    }
    [Fact]
    public async Task SuspendedCompanyCannotStartAPaymentButAnEarlierRequestIsStillReturned()
    {
        var store = new Store { ForbidPlatformLookup = true }; store.Invoice.PayeeId = store.Invoice.TenantId;
        var actor = new BillingActor(); actor.SetVerifiedIdentity(new(Guid.NewGuid(), "BUSINESS_OWNER", "SYSTEM", "COMPANY", store.Invoice.PayerId));
        var payos = new PayOs();
        var service = new PaymentService(store, actor, payos, payos, TimeProvider.System, activity: store);
        var earlier = new CreatePaymentIntent(Guid.NewGuid());
        var first = await service.CreateAsync(store.Invoice.InvoiceId, earlier, default);
        store.Held = true;
        var error = await Assert.ThrowsAsync<BillingException>(() => service.CreateAsync(store.Invoice.InvoiceId, new(Guid.NewGuid()), default));
        Assert.Equal("PAYER_ON_HOLD", error.Code); Assert.Equal(409, error.Status);
        Assert.Equal(first.Intent.PaymentIntentId, (await service.CreateAsync(store.Invoice.InvoiceId, earlier, default)).Intent.PaymentIntentId);
        Assert.Equal(1, payos.Creates);
    }

    private sealed class Credentials(MerchantCredential credential) : IMerchantCredentialSource
    {
        public Task<MerchantCredential?> FindAsync(Guid id, CancellationToken ct) => Task.FromResult<MerchantCredential?>(id == credential.MerchantCredentialId ? credential : null);
        public Task<MerchantCredential?> CurrentPlatformAsync(PaymentProvider provider, CancellationToken ct) => Task.FromResult<MerchantCredential?>(credential);
        public Task<PayOsCredentials?> PayOsAsync(string reference, CancellationToken ct) => throw new NotImplementedException();
    }
    private sealed class PayOs : IPayOsClient, IPayOsRuntime
    {
        public PayOsOrder? Order { get; private set; }
        public PayOsDestination? Destination { get; private set; }
        public int Creates { get; private set; }
        public int Cancels { get; private set; }
        public Dictionary<long, PayOsPaymentState> States { get; } = [];
        public string? QueryStatus { get; set; }
        public string? QueryError { get; set; }
        public string? CreateError { get; set; }
        public long AmountPaid { get; set; }
        public DateTimeOffset? PaidAt { get; set; }
        public long PaidOnCancellation { get; set; }
        public string PlatformClient { get; set; } = "test-client";
        public string PlatformReference { get; set; } = "secret://test/payos";
        public Task<PayOsDestination> PlatformAsync(CancellationToken ct) => DestinationAsync(PlatformClient, PlatformReference, ct);
        public Task<PayOsDestination> DestinationAsync(string clientId, string reference, CancellationToken ct) => Task.FromResult(new PayOsDestination(clientId, reference, new("https://api-merchant.payos.vn/"), new("https://web.example/payment/return"), new("https://web.example/payment/cancel")));
        public Task<PayOsCreateResult> CreateAsync(PayOsDestination destination, PayOsOrder order, CancellationToken ct) { Creates++; Order = order; Destination = destination;
            if (CreateError is not null) throw new BillingException(502, CreateError);
            return Task.FromResult(new PayOsCreateResult(true,"https://pay.payos.vn/web/test")); }
        public Task<PayOsPaymentState> QueryAsync(PayOsDestination destination, long orderCode, CancellationToken ct) { Destination = destination;
            if (QueryError is not null) throw new BillingException(502, QueryError);
            if (States.TryGetValue(orderCode, out var state)) return Task.FromResult(state);
            if (QueryStatus is null) throw new BillingException(503,"CONTROLLED_QUERY");
            return Task.FromResult(new PayOsPaymentState(orderCode, Order!.Amount, AmountPaid, QueryStatus, "ref", PaidAt, "https://pay.payos.vn/web/recovered")); }
        public Task<PayOsPaymentState> CancelAsync(PayOsDestination destination, long orderCode, CancellationToken ct)
        { Cancels++; QueryStatus = "CANCELLED"; AmountPaid = PaidOnCancellation; return QueryAsync(destination, orderCode, ct); }
        public Task<bool> VerifyWebhookAsync(PayOsDestination destination, JsonElement data, string signature, CancellationToken ct) => throw new NotImplementedException();
    }


    private sealed class Store : IPaymentStore, IPaymentActivityGuard, BizConnect.BillingPayment.Application.Invoices.IInvoiceStore
    {
        public Task<T> InSourceTransactionAsync<T>(InvoiceSourceType type, Guid source, Guid tenant, Func<Task<T>> action, CancellationToken ct) => action();
        public async Task<T> InInvoiceTransactionAsync<T>(Guid id, Func<Task<T>> action, CancellationToken ct)
        {
            var status = Invoice.Status; var updated = Invoice.UpdatedAt;
            try { return await action(); }
            catch { Invoice.Status = status; Invoice.UpdatedAt = updated; throw; }
        }
        public Task<IReadOnlyList<Invoice>> BySourceAsync(InvoiceSourceType type, Guid source, Guid? tenant, CancellationToken ct) => Task.FromResult<IReadOnlyList<Invoice>>(
            Invoice.SourceType == type && Invoice.SourceId == source && (tenant is null || Invoice.TenantId == tenant) ? [Invoice] : []);
        public Task<Invoice?> ByIdAsync(Guid id, Guid? tenant, CancellationToken ct) => Task.FromResult<Invoice?>(Invoice.InvoiceId == id && (tenant is null || Invoice.TenantId == tenant) ? Invoice : null);
        public Task<BizConnect.BillingPayment.Application.Configuration.Page<Invoice>> ListAsync(BizConnect.BillingPayment.Application.Invoices.InvoiceQuery query, Guid? tenant, CancellationToken ct) => throw new NotSupportedException();
        public Task<IReadOnlyList<InvoiceLine>> LinesAsync(Guid id, CancellationToken ct) => Task.FromResult<IReadOnlyList<InvoiceLine>>([]);
        public Task<IReadOnlyList<InvoiceStatusHistory>> HistoryAsync(Guid id, CancellationToken ct) => Task.FromResult<IReadOnlyList<InvoiceStatusHistory>>(Histories);
        public Task<IReadOnlyList<ChargeRule>> EffectiveMembershipRulesAsync(Guid tenant, Guid package, DateTimeOffset now, CancellationToken ct) => throw new NotSupportedException();
        public Task<IReadOnlyList<ChargeRule>> EffectiveEventRulesAsync(Guid tenant, Guid e, DateTimeOffset now, CancellationToken ct) => throw new NotSupportedException();
        public void AddInvoice(Invoice invoice, IReadOnlyList<InvoiceLine> lines, InvoiceStatusHistory history) => throw new NotSupportedException();
        public void AddHistory(InvoiceStatusHistory history) => Histories.Add(history);
        public void AddEvent(OutboxMessage message) => Outgoing.Add(message);
        public Invoice Invoice { get; } = new() { InvoiceId = Guid.NewGuid(), SourceType = InvoiceSourceType.EVENT_FEE, SourceId = Guid.NewGuid(), TenantId = Guid.NewGuid(), PayerId = Guid.NewGuid(), PayerType = PayerType.COMPANY, PayeeType = PayeeType.TENANT, TotalAmount = 50000, Status = InvoiceStatus.ISSUED };
        public PaymentChannel? Channel { get; set; } = new() { PaymentChannelId = Guid.NewGuid(), Code = "PAYOS", ProviderCode = PaymentProvider.PAYOS, Status = ActiveStatus.ACTIVE };
        public PaymentIntent? Intent { get; private set; }
        public List<PaymentIntent> OtherIntents { get; } = [];
        public List<InvoiceStatusHistory> Histories { get; } = [];
        public List<OutboxMessage> Outgoing { get; } = [];
        public List<Receipt> Receipts { get; } = [];
        public Task<Receipt?> ReceiptByTransactionAsync(Guid id, CancellationToken ct) => Task.FromResult(Receipts.SingleOrDefault(x => x.PaymentTransactionId == id));
        public void AddReceipt(Receipt receipt) => Receipts.Add(receipt);
        public List<PaymentTransaction> Transactions { get; } = [];
        public List<PaymentAllocation> Allocations { get; } = [];
        public bool ForbidPlatformLookup { get; set; }
        public bool HasTenantDefault { get; set; } = true;
        public bool Held { get; set; }
        public Task EnsureAsync(Invoice invoice, CancellationToken ct)
        {
            BillingActor.Require(!Held, 409, "PAYER_ON_HOLD");
            return Task.CompletedTask;
        }
        public TenantPaymentConfiguration? OverrideConfiguration { get; set; }
        public Task<T> InRequestAsync<T>(Guid key, Func<Task<T>> action, CancellationToken ct) => action();
        public Task<IReadOnlyList<Invoice>> EventFeeInvoicesAsync(Guid tenant, IReadOnlyList<Guid> registrations, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<Invoice>>(tenant == Invoice.TenantId && registrations.Contains(Invoice.SourceId) ? [Invoice] : []);
        public Task<IReadOnlyList<PaymentIntent>> InvoiceIntentsAsync(Guid invoice, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<PaymentIntent>>(Intent is null ? OtherIntents : [Intent, .. OtherIntents]);
        public Task LockInvoiceAsync(Guid id, CancellationToken ct) => Task.CompletedTask;
        public Task LockProviderTransactionAsync(string id, CancellationToken ct) => Task.CompletedTask;
        public Task<Invoice?> InvoiceAsync(Guid id, CancellationToken ct) => Task.FromResult<Invoice?>(Invoice);
        public Task<PaymentIntent?> ByRequestAsync(Guid id, CancellationToken ct) => Task.FromResult(id == Intent?.ClientRequestId ? Intent : null);
        public Task<PaymentIntent?> IntentAsync(Guid id, CancellationToken ct) => Task.FromResult(Intent);
        public Task<PaymentIntent?> ByOrderAsync(string order, CancellationToken ct) => throw new NotImplementedException();
        public Task<PaymentChannel?> ChannelAsync(CancellationToken ct) => ForbidPlatformLookup ? throw new InvalidOperationException("Tenant payments cannot use the platform selection.") : Task.FromResult(Channel);
        public Task<PaymentChannel?> ChannelByIdAsync(Guid id, CancellationToken ct) => Task.FromResult(Channel);
        public Task<TenantPaymentConfiguration?> ConfigurationAsync(Guid id, CancellationToken ct) => Task.FromResult(id == OverrideConfiguration?.TenantPaymentConfigurationId ? OverrideConfiguration : null);
        public Task<TenantPaymentConfiguration?> DefaultForTenantAsync(Guid tenant, CancellationToken ct) => Task.FromResult<TenantPaymentConfiguration?>(OverrideConfiguration ??= (HasTenantDefault ? new() { TenantPaymentConfigurationId = Guid.NewGuid(), TenantId = tenant, PaymentChannelId = Channel!.PaymentChannelId, DestinationType = DestinationType.MERCHANT_ACCOUNT, DestinationReference = "test-client", SecretReference = "secret://test/payos", IsDefault = true, Status = ActiveStatus.ACTIVE } : null));
        public Task<PaymentTransaction?> TransactionAsync(string providerId, CancellationToken ct) => Task.FromResult(Transactions.SingleOrDefault(t => t.ProviderTransactionId == providerId));
        public Task<PaymentWebhookEvent?> WebhookAsync(PaymentProvider provider, string eventId, CancellationToken ct) => throw new NotImplementedException();
        public Task<decimal> AllocatedAsync(Guid invoice, CancellationToken ct) => Task.FromResult(Allocations.Where(a => a.InvoiceId == invoice).Sum(a => a.AllocatedAmount));
        public void AddIntent(PaymentIntent intent) { Intent = intent; }
        public void AddTransaction(PaymentTransaction transaction, PaymentAllocation allocation) { Transactions.Add(transaction); Allocations.Add(allocation); }
        public void AddWebhook(PaymentWebhookEvent webhook) { }
        public void AddTransition(InvoiceStatusHistory history, OutboxMessage outgoing) { Histories.Add(history); Outgoing.Add(outgoing); }
        public Task SaveAsync(CancellationToken ct) => Task.CompletedTask;
    }

}
