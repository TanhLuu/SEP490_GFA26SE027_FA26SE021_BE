using System.Text.Json;
using BizConnect.BillingPayment.Application.Configuration;
using BizConnect.BillingPayment.Application.Finance;
using BizConnect.BillingPayment.Application.Payments;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.Domain.Policies;
using Xunit;

namespace BizConnect.BillingPayment.UnitTests;

public class BillingPaymentDomainTests
{
    private readonly DateTimeOffset _t0 = new(2026, 10, 29, 3, 0, 0, TimeSpan.Zero);

    private sealed class FakeClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private sealed class InMemoryPaymentStore : IPaymentStore
    {
        public readonly Dictionary<Guid, Invoice> Invoices = new();
        public readonly Dictionary<Guid, PaymentIntent> Intents = new();
        public readonly Dictionary<Guid, PaymentChannel> Channels = new();
        public readonly List<PaymentTransaction> Transactions = new();
        public readonly List<PaymentAllocation> Allocations = new();
        public readonly List<Receipt> Receipts = new();
        public readonly List<InvoiceStatusHistory> Transitions = new();

        public Task<T> InRequestAsync<T>(Guid key, Func<Task<T>> action, CancellationToken ct) => action();
        public Task<IReadOnlyList<Invoice>> EventFeeInvoicesAsync(Guid tenant, IReadOnlyList<Guid> registrations, CancellationToken ct)
            => Task.FromResult<IReadOnlyList<Invoice>>(Array.Empty<Invoice>());
        public Task<IReadOnlyList<PaymentIntent>> InvoiceIntentsAsync(Guid invoice, CancellationToken ct)
            => Task.FromResult<IReadOnlyList<PaymentIntent>>(Intents.Values.Where(i => i.InvoiceId == invoice).ToList());
        public Task LockInvoiceAsync(Guid id, CancellationToken ct) => Task.CompletedTask;
        public Task LockProviderTransactionAsync(string id, CancellationToken ct) => Task.CompletedTask;
        public Task<Invoice?> InvoiceAsync(Guid id, CancellationToken ct)
            => Task.FromResult(Invoices.TryGetValue(id, out var inv) ? inv : null);
        public Task<PaymentIntent?> ByRequestAsync(Guid id, CancellationToken ct)
            => Task.FromResult(Intents.Values.FirstOrDefault(i => i.ClientRequestId == id));
        public Task<PaymentIntent?> IntentAsync(Guid id, CancellationToken ct)
            => Task.FromResult(Intents.TryGetValue(id, out var pi) ? pi : null);
        public Task<PaymentIntent?> ByOrderAsync(string order, CancellationToken ct)
            => Task.FromResult(Intents.Values.FirstOrDefault(i => i.ProviderReference == order));
        public Task<PaymentChannel?> ChannelAsync(CancellationToken ct)
            => Task.FromResult(Channels.Values.FirstOrDefault());
        public Task<PaymentChannel?> ChannelByIdAsync(Guid id, CancellationToken ct)
            => Task.FromResult(Channels.TryGetValue(id, out var ch) ? ch : null);
        public Task<TenantPaymentConfiguration?> ConfigurationAsync(Guid id, CancellationToken ct)
            => Task.FromResult<TenantPaymentConfiguration?>(null);
        public Task<TenantPaymentConfiguration?> DefaultForTenantAsync(Guid tenant, CancellationToken ct)
            => Task.FromResult<TenantPaymentConfiguration?>(null);
        public Task<PaymentTransaction?> TransactionAsync(string providerId, CancellationToken ct)
            => Task.FromResult(Transactions.FirstOrDefault(t => t.ProviderTransactionId == providerId));
        public Task<PaymentWebhookEvent?> WebhookAsync(PaymentProvider provider, string eventId, CancellationToken ct)
            => Task.FromResult<PaymentWebhookEvent?>(null);
        public Task<decimal> AllocatedAsync(Guid invoice, CancellationToken ct)
            => Task.FromResult(Allocations.Where(a => a.InvoiceId == invoice).Sum(a => a.AllocatedAmount));
        public Task<Receipt?> ReceiptByTransactionAsync(Guid transactionId, CancellationToken ct)
            => Task.FromResult(Receipts.FirstOrDefault(r => r.PaymentTransactionId == transactionId));
        public void AddReceipt(Receipt receipt) => Receipts.Add(receipt);
        public void AddIntent(PaymentIntent intent) => Intents[intent.PaymentIntentId] = intent;
        public void AddTransaction(PaymentTransaction transaction, PaymentAllocation allocation)
        {
            Transactions.Add(transaction);
            Allocations.Add(allocation);
        }
        public void AddWebhook(PaymentWebhookEvent webhook) { }
        public void AddTransition(InvoiceStatusHistory history, OutboxMessage outgoing) => Transitions.Add(history);
        public Task SaveAsync(CancellationToken ct) => Task.CompletedTask;
    }

    private sealed class FakePayOsRuntime(PayOsDestination destination) : IPayOsRuntime
    {
        public Task<PayOsDestination> PlatformAsync(CancellationToken ct) => Task.FromResult(destination);
        public Task<PayOsDestination> DestinationAsync(string clientId, string reference, CancellationToken ct) => Task.FromResult(destination);
    }

    private sealed class FakePayOsClient(PayOsPaymentState state) : IPayOsClient
    {
        public Task<PayOsCreateResult> CreateAsync(PayOsDestination destination, PayOsOrder order, CancellationToken ct)
            => Task.FromResult(new PayOsCreateResult(true, "http://checkout.url"));
        public Task<PayOsPaymentState> QueryAsync(PayOsDestination destination, long orderCode, CancellationToken ct)
            => Task.FromResult(state);
        public Task<PayOsPaymentState> CancelAsync(PayOsDestination destination, long orderCode, CancellationToken ct)
            => Task.FromResult(state);
        public Task<bool> VerifyWebhookAsync(PayOsDestination destination, JsonElement data, string signature, CancellationToken ct)
            => Task.FromResult(true);
    }

    [Fact(DisplayName = "FN-052-01-TC01: Giá trị tiền tại miền hợp lệ và ngoài miền")]
    public void FN052_01_TC01_ConfigurationRules_Amount_UpperBoundary_ReturnsTrue()
    {
        var maxAmount = 9999999999999999.99m;
        var isValid = ConfigurationRules.Amount(maxAmount);
        Assert.True(isValid);

        var isNegativeValid = ConfigurationRules.Amount(-1m);
        Assert.False(isNegativeValid);
    }

    [Fact(DisplayName = "FN-052-01-TC02: Provider/channel ngoài danh mục hỗ trợ")]
    public void FN052_01_TC02_ConfigurationRules_SupportedChannel_UnknownProvider_ReturnsFalse()
    {
        var channel = new PaymentChannel
        {
            PaymentChannelId = Guid.NewGuid(),
            ProviderCode = (PaymentProvider)999, // Không xác định
            Code = "UNKNOWN_CHANNEL",
            DisplayName = "Kênh không hỗ trợ",
            ChannelType = PaymentChannelType.ONLINE_GATEWAY,
            Status = ActiveStatus.ACTIVE
        };

        var isValid = ConfigurationRules.SupportedChannel(channel);
        Assert.False(isValid);
    }

    [Fact(DisplayName = "FN-052-01-TC03: Khoảng cấu hình hiệu lực đảo ngược")]
    public void FN052_01_TC03_ConfigurationRules_Period_InvertedRange_ReturnsFalse()
    {
        var from = _t0;
        var to = _t0.AddSeconds(-1);
        var isValid = ConfigurationRules.Period(from, to);
        Assert.False(isValid);
    }

    [Fact(DisplayName = "FN-052-01-TC04: Hai cấu hình nhận tiền chồng hiệu lực trái quy tắc")]
    public void FN052_01_TC04_ConfigurationRules_Overlaps_OverlappingRanges_ReturnsTrue()
    {
        var from = _t0;
        var to = _t0.AddHours(2);
        var otherFrom = _t0.AddHours(1);
        var otherTo = _t0.AddHours(3);

        var overlaps = ConfigurationRules.Overlaps(from, to, otherFrom, otherTo);
        Assert.True(overlaps);
    }

    [Fact(DisplayName = "FN-052-01-TC05: Secret reference không hợp lệ")]
    public void FN052_01_TC05_ConfigurationRules_SecretReference_InvalidScheme_ReturnsFalse()
    {
        var invalidUri = "https://example.test/key?token=x";
        var isValid = ConfigurationRules.SecretReference(invalidUri);
        Assert.False(isValid);

        var validUri = "secret://vault/payos-key";
        var isValidScheme = ConfigurationRules.SecretReference(validUri);
        Assert.True(isValidScheme);
    }

    [Fact(DisplayName = "FN-052-01-TC06: Khoảng hiệu lực tiếp giáp")]
    public void FN052_01_TC06_ConfigurationRules_Overlaps_ContiguousRanges_ReturnsFalse()
    {
        var from = _t0;
        var to = _t0.AddHours(1);
        var otherFrom = _t0.AddHours(1);
        var otherTo = _t0.AddHours(2);

        var overlaps = ConfigurationRules.Overlaps(from, to, otherFrom, otherTo);
        Assert.False(overlaps);
    }

    [Fact(DisplayName = "FN-053-01-TC01: AA của T2 quản trị thanh toán T1")]
    public void FN053_01_TC01_BillingActor_Association_DifferentTenant_ThrowsForbidden()
    {
        var tenant1 = Guid.NewGuid();
        var tenant2 = Guid.NewGuid();
        var actor = new BillingActor();
        actor.SetVerifiedIdentity(new BillingIdentity(Guid.NewGuid(), "ASSOCIATION_ADMIN", "SYSTEM", "TENANT", tenant2));

        var ex = Assert.Throws<BillingException>(() => actor.Association(tenant1));
        Assert.Equal("TENANT_ADMINISTRATION_FORBIDDEN", ex.Code);
        Assert.Equal(403, ex.Status);
    }

    [Fact(DisplayName = "FN-053-01-TC02: AA đúng tenant nhận tiền T1")]
    public void FN053_01_TC02_BillingActor_Association_MatchingTenant_Success()
    {
        var tenant1 = Guid.NewGuid();
        var actor = new BillingActor();
        actor.SetVerifiedIdentity(new BillingIdentity(Guid.NewGuid(), "ASSOCIATION_ADMIN", "SYSTEM", "TENANT", tenant1));

        actor.Association(tenant1); // Không ném exception
        Assert.NotNull(actor.Identity);
    }

    [Fact(DisplayName = "FN-054-02-TC01: Chuẩn hóa timestamp có offset sang UTC")]
    public void FN054_02_TC01_InvoiceRules_Utc_NormalizesOffsetProperly()
    {
        var vnTime = new DateTimeOffset(2026, 10, 29, 10, 0, 0, TimeSpan.FromHours(7));
        var utc = InvoiceRules.Utc(vnTime);

        Assert.Equal(TimeSpan.Zero, utc.Offset);
        Assert.Equal(new DateTimeOffset(2026, 10, 29, 3, 0, 0, TimeSpan.Zero), utc);
    }

    [Fact(DisplayName = "FN-054-03-TC01: Yêu cầu biên nhận cho hóa đơn chưa thanh toán")]
    public void FN054_03_TC01_FinancialRules_AutomaticReceipt_UnpaidInvoice_ThrowsException()
    {
        var invoice = new Invoice
        {
            InvoiceId = Guid.NewGuid(),
            Status = InvoiceStatus.ISSUED,
            PaidAmount = 0m,
            TotalAmount = 500000m
        };
        var payment = new PaymentTransaction
        {
            PaymentTransactionId = Guid.NewGuid(),
            TransactionType = TransactionType.PAYMENT,
            Status = PaymentTransactionStatus.SUCCEEDED,
            PaymentIntentId = Guid.NewGuid(),
            VerifiedAt = DateTimeOffset.UtcNow,
            Amount = 500000m
        };

        var ex = Assert.Throws<BillingException>(() =>
            FinancialRules.AutomaticReceipt(invoice, payment, invoice.InvoiceId, DateTimeOffset.UtcNow));
        Assert.Equal("RECEIPT_INVOICE_NOT_COLLECTED", ex.Code);
    }

    [Fact(DisplayName = "FN-054-03-TC02: Quy tắc quyền của handler — Xem lịch sử thanh toán và biên nhận")]
    public void FN054_03_TC02_PaymentRules_Access_DifferentCompanyPayer_ThrowsForbidden()
    {
        var company1 = Guid.NewGuid();
        var company2 = Guid.NewGuid();
        var identity = new BillingIdentity(Guid.NewGuid(), "BUSINESS_OWNER", "SYSTEM", "COMPANY", company2);
        var invoice = new Invoice
        {
            InvoiceId = Guid.NewGuid(),
            PayerType = PayerType.COMPANY,
            PayerId = company1, // Invoice thuộc company 1
            TenantId = Guid.NewGuid()
        };

        var ex = Assert.Throws<BillingException>(() =>
            PaymentRules.Access(identity, invoice, initiation: false));
        Assert.Equal("PAYMENT_SCOPE_FORBIDDEN", ex.Code);
    }

    [Fact(DisplayName = "FN-055-01-TC01: Dòng hóa đơn có số tiền âm")]
    public void FN055_01_TC01_InvoiceRules_LineAmount_NegativeUnitPrice_ThrowsException()
    {
        var ex = Assert.Throws<InvoicePolicyException>(() =>
            InvoiceRules.LineAmount(1m, -1m));
        Assert.Equal("INVALID_LINE_UNIT_PRICE", ex.Code);
    }

    [Fact(DisplayName = "FN-055-01-TC02: Tổng hóa đơn không khớp các dòng")]
    public void FN055_01_TC02_InvoiceRules_ValidateDraftForIssue_MismatchedTotal_ThrowsException()
    {
        var invoiceId = Guid.NewGuid();
        var invoice = new Invoice
        {
            InvoiceId = invoiceId,
            Status = InvoiceStatus.DRAFT,
            Subtotal = 90000m, // Sai subtotal
            TotalAmount = 90000m,
            DiscountAmount = 0m
        };

        var lines = new List<InvoiceLine>
        {
            new() { InvoiceLineId = Guid.NewGuid(), InvoiceId = invoiceId, Quantity = 1, UnitPrice = 100000m, Amount = 100000m }
        };

        var ex = Assert.Throws<InvoicePolicyException>(() =>
            InvoiceRules.ValidateDraftForIssue(invoice, lines));
        Assert.Equal("INVOICE_TOTAL_INVARIANT_VIOLATION", ex.Code);
    }

    [Fact(DisplayName = "FN-055-01-TC03: Payer/payee không hợp lệ")]
    public void FN055_01_TC03_InvoiceRules_Parties_MismatchedParties_ThrowsException()
    {
        var tenantId = Guid.NewGuid();
        // Sai: MEMBERSHIP_FEE mà PayerType lại là TENANT
        var invalidParties = new InvoiceParties(tenantId, PayerType.TENANT, tenantId, PayeeType.TENANT, tenantId);

        var ex = Assert.Throws<InvoicePolicyException>(() =>
            InvoiceRules.Parties(InvoiceSourceType.MEMBERSHIP_FEE, invalidParties));
        Assert.Equal("INVALID_INVOICE_PARTIES", ex.Code);
    }

    [Fact(DisplayName = "FN-055-01-TC04: DRAFT đủ điều kiện được phát hành")]
    public void FN055_01_TC04_InvoiceRules_Transition_DraftToIssued_Success()
    {
        var tenantId = Guid.NewGuid();
        var companyId = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;
        var invoice = new Invoice
        {
            InvoiceId = Guid.NewGuid(),
            Status = InvoiceStatus.DRAFT,
            Version = 7,
            PaidAmount = 0,
            TenantId = tenantId,
            SourceType = InvoiceSourceType.MEMBERSHIP_FEE,
            PayerType = PayerType.COMPANY,
            PayerId = companyId,
            PayeeType = PayeeType.TENANT,
            PayeeId = tenantId
        };

        InvoiceRules.Transition(invoice, InvoiceStatus.ISSUED, expectedVersion: 7, now: now, actor: ActorType.ACCOUNT, actorId: Guid.NewGuid(), reason: null);

        Assert.Equal(InvoiceStatus.ISSUED, invoice.Status);
    }

    [Fact(DisplayName = "FN-055-01-TC05: Số tiền PayOS ngoài miền hợp lệ")]
    public void FN055_01_TC05_ConfigurationRules_PayableAmount_Below1000_ReturnsFalse()
    {
        var amountBelow1000 = 999m;
        var isPayable = ConfigurationRules.PayableAmount(amountBelow1000);
        Assert.False(isPayable);

        var validAmount = 1000m;
        var isValid = ConfigurationRules.PayableAmount(validAmount);
        Assert.True(isValid);
    }

    [Fact(DisplayName = "FN-055-02-TC01: Đối soát provider đã xác minh đủ tiền cho invoice ISSUED")]
    public async Task FN055_02_TC01_PaymentService_RefreshAsync_IssuedInvoicePaid_UpdatesStore()
    {
        var store = new InMemoryPaymentStore();
        var actor = new BillingActor();
        var now = DateTimeOffset.UtcNow;
        var clock = new FakeClock(now);

        var destination = new PayOsDestination("MERCHANT_CLIENT_123", "secret", new Uri("http://endpoint"), new Uri("http://return"), new Uri("http://cancel"));
        var runtime = new FakePayOsRuntime(destination);

        var invoice = new Invoice
        {
            InvoiceId = Guid.NewGuid(),
            Status = InvoiceStatus.ISSUED,
            PaidAmount = 0m,
            TotalAmount = 500000m,
            DueAt = now.AddDays(1),
            TenantId = Guid.NewGuid(),
            PayerType = PayerType.COMPANY,
            PayerId = Guid.NewGuid(),
            PayeeType = PayeeType.PLATFORM,
            SourceType = InvoiceSourceType.PLATFORM_SUBSCRIPTION,
            InvoiceNumber = "INV-001",
            Version = 1,
            CreatedAt = now.AddHours(-1),
            UpdatedAt = now.AddHours(-1)
        };
        store.Invoices[invoice.InvoiceId] = invoice;

        var channel = new PaymentChannel
        {
            PaymentChannelId = Guid.NewGuid(),
            ProviderCode = PaymentProvider.PAYOS,
            Status = ActiveStatus.ACTIVE
        };
        store.Channels[channel.PaymentChannelId] = channel;

        var orderCode = 123456L;
        var intent = new PaymentIntent
        {
            PaymentIntentId = Guid.NewGuid(),
            InvoiceId = invoice.InvoiceId,
            ClientRequestId = Guid.NewGuid(),
            PaymentChannelId = channel.PaymentChannelId,
            RequestedAmount = 500000m,
            Status = PaymentIntentStatus.PENDING,
            DestinationReferenceSnapshot = "MERCHANT_CLIENT_123",
            ProviderReference = orderCode.ToString(),
            CreatedAt = now.AddMinutes(-2),
            UpdatedAt = now.AddMinutes(-2)
        };
        store.Intents[intent.PaymentIntentId] = intent;

        // Set actor as reader (SUPER_ADMIN) so PaymentRules.Access passes
        actor.SetVerifiedIdentity(new BillingIdentity(Guid.NewGuid(), "SUPER_ADMIN", "SYSTEM", "PLATFORM", null));

        // Fake PayOS provider returns verified paid state
        var providerState = new PayOsPaymentState(orderCode, 500000L, 500000L, "PAID", "REF_TRANS_001", now, null, null);
        var payOsClient = new FakePayOsClient(providerState);

        var service = new PaymentService(store, actor, runtime, payOsClient, clock);

        var view = await service.RefreshAsync(intent.PaymentIntentId, CancellationToken.None);

        Assert.Equal(PaymentIntentStatus.SUCCEEDED, intent.Status);
        Assert.Equal(InvoiceStatus.PAID, invoice.Status);
        Assert.Equal(500000m, invoice.PaidAmount);
        Assert.Single(store.Transactions);
        Assert.Equal("PAYOS-REF_TRANS_001", store.Transactions[0].ProviderTransactionId);
        Assert.Single(store.Receipts);
        Assert.Equal(invoice.InvoiceId, store.Receipts[0].InvoiceId);
        Assert.Equal(store.Transactions[0].PaymentTransactionId, store.Receipts[0].PaymentTransactionId);
        Assert.False(string.IsNullOrWhiteSpace(store.Receipts[0].ReceiptNumber));
    }

    [Fact(DisplayName = "FN-055-02-TC02: Quy tắc quyền của handler — Tra cứu và đối soát lần thanh toán")]
    public void FN055_02_TC02_PaymentRules_Access_DifferentCompanyPayer_Initiation_ThrowsForbidden()
    {
        var company1 = Guid.NewGuid();
        var company2 = Guid.NewGuid();
        var identity = new BillingIdentity(Guid.NewGuid(), "BUSINESS_OWNER", "SYSTEM", "COMPANY", company2);
        var invoice = new Invoice
        {
            InvoiceId = Guid.NewGuid(),
            PayerType = PayerType.COMPANY,
            PayerId = company1,
            TenantId = Guid.NewGuid()
        };

        var ex = Assert.Throws<BillingException>(() =>
            PaymentRules.Access(identity, invoice, initiation: true));
        Assert.Equal("PAYMENT_SCOPE_FORBIDDEN", ex.Code);
    }

    [Fact(DisplayName = "FN-055-02-TC03: Company C1 đọc đúng invoice mình phải trả")]
    public void FN055_02_TC03_PaymentRules_Access_MatchingCompanyPayer_Success()
    {
        var company1 = Guid.NewGuid();
        var identity = new BillingIdentity(Guid.NewGuid(), "BUSINESS_OWNER", "SYSTEM", "COMPANY", company1);
        var invoice = new Invoice
        {
            InvoiceId = Guid.NewGuid(),
            PayerType = PayerType.COMPANY,
            PayerId = company1,
            TenantId = Guid.NewGuid()
        };

        PaymentRules.Access(identity, invoice, initiation: true); // Không ném exception
    }

    [Fact(DisplayName = "FN-056-01-TC01: PAID bị chuyển VOID")]
    public void FN056_01_TC01_InvoiceRules_Transition_PaidToVoid_ThrowsException()
    {
        var invoice = new Invoice
        {
            InvoiceId = Guid.NewGuid(),
            Status = InvoiceStatus.PAID,
            PaidAmount = 100000m,
            TotalAmount = 100000m,
            Version = 1,
            TenantId = Guid.NewGuid(),
            PayerType = PayerType.COMPANY,
            PayerId = Guid.NewGuid(),
            PayeeType = PayeeType.TENANT,
            PayeeId = Guid.NewGuid()
        };

        var ex = Assert.Throws<InvoicePolicyException>(() =>
            InvoiceRules.Transition(invoice, InvoiceStatus.VOID, expectedVersion: 1, now: DateTimeOffset.UtcNow, actor: ActorType.ACCOUNT, actorId: Guid.NewGuid(), reason: null));
        Assert.Equal("INVALID_INVOICE_TRANSITION", ex.Code);
    }

    [Fact(DisplayName = "FN-056-01-TC02: Quy tắc quyền của handler — Hủy hóa đơn chưa thu theo bên nhận")]
    public void FN056_01_TC02_PaymentRules_Receiver_DifferentTenant_ThrowsForbidden()
    {
        var tenant1 = Guid.NewGuid();
        var tenant2 = Guid.NewGuid();
        var identity = new BillingIdentity(Guid.NewGuid(), "ASSOCIATION_ADMIN", "SYSTEM", "TENANT", tenant2);
        var invoice = new Invoice
        {
            InvoiceId = Guid.NewGuid(),
            SourceType = InvoiceSourceType.MEMBERSHIP_FEE,
            PayeeType = PayeeType.TENANT,
            PayeeId = tenant1,
            TenantId = tenant1
        };

        var ex = Assert.Throws<BillingException>(() =>
            PaymentRules.Receiver(identity, invoice));
        Assert.Equal("INVOICE_RECEIVER_REQUIRED", ex.Code);
    }

    [Fact(DisplayName = "FN-056-01-TC03: AA đúng bên nhận tiền của invoice")]
    public void FN056_01_TC03_PaymentRules_Receiver_MatchingTenant_Success()
    {
        var tenant1 = Guid.NewGuid();
        var identity = new BillingIdentity(Guid.NewGuid(), "ASSOCIATION_ADMIN", "SYSTEM", "TENANT", tenant1);
        var invoice = new Invoice
        {
            InvoiceId = Guid.NewGuid(),
            SourceType = InvoiceSourceType.MEMBERSHIP_FEE,
            PayeeType = PayeeType.TENANT,
            PayeeId = tenant1,
            TenantId = tenant1
        };

        PaymentRules.Receiver(identity, invoice); // Không ném exception
    }

    // --- Bổ sung Report 5: ca Normal/Abnormal/Boundary còn thiếu ---

    [Fact(DisplayName = "FN-054-02-TC06: SA và AA bên nhận xem chi tiết hóa đơn hội phí")]
    public void FN054_02_TC06_PaymentRules_Access_PlatformAndTenantReaders_Allowed()
    {
        var tenant = Guid.NewGuid();
        var invoice = new Invoice
        {
            InvoiceId = Guid.NewGuid(),
            TenantId = tenant,
            PayerType = PayerType.COMPANY,
            PayerId = Guid.NewGuid()
        };
        var superAdmin = new BillingIdentity(Guid.NewGuid(), "SUPER_ADMIN", "SYSTEM", "PLATFORM", null);
        var associationAdmin = new BillingIdentity(Guid.NewGuid(), "ASSOCIATION_ADMIN", "SYSTEM", "TENANT", tenant);

        var ex = Record.Exception(() =>
        {
            PaymentRules.Access(superAdmin, invoice, initiation: false);
            PaymentRules.Access(associationAdmin, invoice, initiation: false);
        });
        Assert.Null(ex);
    }

    [Fact(DisplayName = "FN-054-02-TC07: SA mở thanh toán thay bên trả")]
    public void FN054_02_TC07_PaymentRules_Access_SuperAdminInitiation_ThrowsForbidden()
    {
        var invoice = new Invoice
        {
            InvoiceId = Guid.NewGuid(),
            TenantId = Guid.NewGuid(),
            PayerType = PayerType.COMPANY,
            PayerId = Guid.NewGuid()
        };
        var superAdmin = new BillingIdentity(Guid.NewGuid(), "SUPER_ADMIN", "SYSTEM", "PLATFORM", null);

        var ex = Assert.Throws<BillingException>(() => PaymentRules.Access(superAdmin, invoice, initiation: true));
        Assert.Equal("PAYMENT_SCOPE_FORBIDDEN", ex.Code);
    }

    [Fact(DisplayName = "FN-054-02-TC08: Timestamp có phần nhỏ hơn micro giây")]
    public void FN054_02_TC08_InvoiceRules_Utc_TruncatesToMicroseconds()
    {
        var value = new DateTimeOffset(2026, 10, 29, 3, 0, 0, TimeSpan.Zero).AddTicks(1_234_567);

        var utc = InvoiceRules.Utc(value);

        Assert.Equal(value.UtcTicks - 7, utc.UtcTicks);
        Assert.Equal(0, utc.UtcTicks % 10);
        Assert.Equal(utc, InvoiceRules.Utc(utc));
    }

    [Fact(DisplayName = "FN-054-03-TC05: Phát hành biên nhận cho hóa đơn đã thu đủ")]
    public void FN054_03_TC05_FinancialRules_AutomaticReceipt_PaidInvoice_IssuesReceipt()
    {
        var invoice = new Invoice
        {
            InvoiceId = Guid.NewGuid(),
            Status = InvoiceStatus.PAID,
            PaidAmount = 500000m,
            TotalAmount = 500000m
        };
        var payment = new PaymentTransaction
        {
            PaymentTransactionId = Guid.NewGuid(),
            TransactionType = TransactionType.PAYMENT,
            Status = PaymentTransactionStatus.SUCCEEDED,
            PaymentIntentId = Guid.NewGuid(),
            VerifiedAt = _t0,
            Amount = 500000m
        };

        var receipt = FinancialRules.AutomaticReceipt(invoice, payment, invoice.InvoiceId, _t0);

        Assert.Equal(invoice.InvoiceId, receipt.InvoiceId);
        Assert.Equal(payment.PaymentTransactionId, receipt.PaymentTransactionId);
        Assert.Equal("RC-" + payment.PaymentTransactionId.ToString("N"), receipt.ReceiptNumber);
        Assert.Equal(_t0, receipt.IssuedAt);
    }

    [Fact(DisplayName = "FN-054-03-TC06: Doanh nghiệp bên trả xem biên nhận của mình")]
    public void FN054_03_TC06_PaymentRules_Access_OwnCompanyPayer_Allowed()
    {
        var company = Guid.NewGuid();
        var identity = new BillingIdentity(Guid.NewGuid(), "BUSINESS_OWNER", "SYSTEM", "COMPANY", company);
        var invoice = new Invoice
        {
            InvoiceId = Guid.NewGuid(),
            PayerType = PayerType.COMPANY,
            PayerId = company,
            TenantId = Guid.NewGuid()
        };

        var ex = Record.Exception(() => PaymentRules.Access(identity, invoice, initiation: false));
        Assert.Null(ex);
    }
}
