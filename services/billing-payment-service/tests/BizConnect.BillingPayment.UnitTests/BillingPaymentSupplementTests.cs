using BizConnect.BillingPayment.Application.Configuration;
using BizConnect.BillingPayment.Application.Payments;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.Domain.Policies;
using Xunit;

namespace BizConnect.BillingPayment.UnitTests;

// Bổ sung Report 5: nâng độ phủ nhánh ≥80% cho các quy tắc thanh toán, hóa đơn và cấu hình kênh nhận tiền.
public class BillingPaymentSupplementTests
{
    private static readonly DateTimeOffset T0 = new(2026, 10, 29, 3, 0, 0, TimeSpan.Zero);
    private static readonly Guid T1 = Guid.NewGuid();
    private static readonly Guid C1 = Guid.NewGuid();

    private static BillingIdentity Sa() => new(Guid.NewGuid(), "SUPER_ADMIN", "SYSTEM", "PLATFORM", null);
    private static BillingIdentity Aa(Guid tenant) => new(Guid.NewGuid(), "ASSOCIATION_ADMIN", "SYSTEM", "TENANT", tenant);
    private static BillingIdentity Owner(Guid company) => new(Guid.NewGuid(), "BUSINESS_OWNER", "SYSTEM", "COMPANY", company);

    private static Invoice MembershipInvoice(InvoiceStatus status = InvoiceStatus.ISSUED, decimal paid = 0) => new()
    {
        InvoiceId = Guid.NewGuid(),
        TenantId = T1,
        SourceType = InvoiceSourceType.MEMBERSHIP_FEE,
        SourceId = Guid.NewGuid(),
        PayerType = PayerType.COMPANY,
        PayerId = C1,
        PayeeType = PayeeType.TENANT,
        PayeeId = T1,
        Status = status,
        PaidAmount = paid,
        TotalAmount = 500000m,
        Version = 2
    };

    private static Invoice PlatformInvoice() => new()
    {
        InvoiceId = Guid.NewGuid(),
        TenantId = T1,
        SourceType = InvoiceSourceType.PLATFORM_SUBSCRIPTION,
        SourceId = Guid.NewGuid(),
        PayerType = PayerType.TENANT,
        PayerId = T1,
        PayeeType = PayeeType.PLATFORM,
        PayeeId = null,
        Status = InvoiceStatus.ISSUED,
        TotalAmount = 2000000m,
        Version = 2
    };

    // ---------- FN-056-01 Hủy hóa đơn chưa thu theo quyền bên nhận ----------

    [Fact(DisplayName = "FN-056-01-TC07: SA là bên nhận của hóa đơn gói nền tảng")]
    public void FN056_01_TC07_PaymentRules_Receiver_SuperAdminPlatformInvoice_Allowed()
    {
        var ex = Record.Exception(() => PaymentRules.Receiver(Sa(), PlatformInvoice()));
        Assert.Null(ex);
    }

    [Fact(DisplayName = "FN-056-01-TC08: SA hủy hóa đơn hội phí mà bên nhận là hiệp hội")]
    public void FN056_01_TC08_PaymentRules_Receiver_SuperAdminTenantInvoice_Forbidden()
    {
        var ex = Assert.Throws<BillingException>(() => PaymentRules.Receiver(Sa(), MembershipInvoice()));
        Assert.Equal("INVOICE_RECEIVER_REQUIRED", ex.Code);
    }

    [Fact(DisplayName = "FN-056-01-TC09: AA, doanh nghiệp hoặc chưa đăng nhập hủy hóa đơn không phải mình nhận")]
    public void FN056_01_TC09_PaymentRules_Receiver_NonReceivers_Forbidden()
    {
        Assert.Equal("INVOICE_RECEIVER_REQUIRED", Assert.Throws<BillingException>(() => PaymentRules.Receiver(Aa(T1), PlatformInvoice())).Code);
        Assert.Equal("INVOICE_RECEIVER_REQUIRED", Assert.Throws<BillingException>(() => PaymentRules.Receiver(Aa(Guid.NewGuid()), MembershipInvoice())).Code);
        Assert.Equal("INVOICE_RECEIVER_REQUIRED", Assert.Throws<BillingException>(() => PaymentRules.Receiver(Owner(C1), MembershipInvoice())).Code);
        Assert.Equal("INVOICE_RECEIVER_REQUIRED", Assert.Throws<BillingException>(() =>
            PaymentRules.Receiver(new BillingIdentity(Guid.NewGuid(), "ASSOCIATION_ADMIN", "CUSTOM", "TENANT", T1), MembershipInvoice())).Code);
        Assert.Equal("UNAUTHENTICATED", Assert.Throws<BillingException>(() => PaymentRules.Receiver(null, MembershipInvoice())).Code);
    }

    [Fact(DisplayName = "FN-056-01-TC10: Hủy hóa đơn ISSUED chưa thu")]
    public void FN056_01_TC10_InvoiceRules_Transition_IssuedToVoid_Recorded()
    {
        var invoice = MembershipInvoice();
        var actor = Guid.NewGuid();

        var history = InvoiceRules.Transition(invoice, InvoiceStatus.VOID, 2, T0, ActorType.ACCOUNT, actor, "Hội viên không gia hạn");

        Assert.Equal(InvoiceStatus.VOID, invoice.Status);
        Assert.Equal(InvoiceStatus.ISSUED, history.FromStatus);
        Assert.Equal(actor, history.ChangedById);
    }

    [Fact(DisplayName = "FN-056-01-TC11: Hủy hóa đơn sai version, actor hoặc lý do quá dài")]
    public void FN056_01_TC11_InvoiceRules_Transition_InvalidInput_Throws()
    {
        Assert.Equal("INVOICE_VERSION_CONFLICT", Assert.Throws<InvoicePolicyException>(() =>
            InvoiceRules.Transition(MembershipInvoice(), InvoiceStatus.VOID, 1, T0, ActorType.SYSTEM, null, null)).Code);
        Assert.Equal("INVALID_INVOICE_ACTOR", Assert.Throws<InvoicePolicyException>(() =>
            InvoiceRules.Transition(MembershipInvoice(), InvoiceStatus.VOID, 2, T0, ActorType.ACCOUNT, null, null)).Code);
        Assert.Equal("INVALID_HISTORY_REASON", Assert.Throws<InvoicePolicyException>(() =>
            InvoiceRules.Transition(MembershipInvoice(), InvoiceStatus.VOID, 2, T0, ActorType.SYSTEM, null, new string('r', 501))).Code);
        Assert.Equal("INVALID_INVOICE_TRANSITION", Assert.Throws<InvoicePolicyException>(() =>
            InvoiceRules.Transition(MembershipInvoice(), InvoiceStatus.PAID, 2, T0, ActorType.SYSTEM, null, null)).Code);
    }

    // ---------- FN-055-01 Mở checkout và tạo yêu cầu thanh toán ----------

    [Fact(DisplayName = "FN-055-01-TC11: Bên trả/bên nhận hợp lệ cho từng loại nguồn hóa đơn")]
    public void FN055_01_TC11_InvoiceRules_Parties_ValidCombinations_Pass()
    {
        var ex = Record.Exception(() =>
        {
            InvoiceRules.Parties(InvoiceSourceType.PLATFORM_SUBSCRIPTION, new(T1, PayerType.TENANT, T1, PayeeType.PLATFORM, null));
            InvoiceRules.Parties(InvoiceSourceType.MEMBERSHIP_FEE, new(T1, PayerType.COMPANY, C1, PayeeType.TENANT, T1));
            InvoiceRules.Parties(InvoiceSourceType.EVENT_FEE, new(T1, PayerType.COMPANY, C1, PayeeType.TENANT, T1));
        });
        Assert.Null(ex);
    }

    [Fact(DisplayName = "FN-055-01-TC12: Bên trả/bên nhận sai cho gói nền tảng và hội phí")]
    public void FN055_01_TC12_InvoiceRules_Parties_InvalidCombinations_Throws()
    {
        string Code(InvoiceSourceType s, InvoiceParties p) => Assert.Throws<InvoicePolicyException>(() => InvoiceRules.Parties(s, p)).Code;

        Assert.Equal("INVALID_INVOICE_PARTIES", Code(InvoiceSourceType.PLATFORM_SUBSCRIPTION, new(T1, PayerType.COMPANY, C1, PayeeType.PLATFORM, null)));
        Assert.Equal("INVALID_INVOICE_PARTIES", Code(InvoiceSourceType.PLATFORM_SUBSCRIPTION, new(T1, PayerType.TENANT, Guid.NewGuid(), PayeeType.PLATFORM, null)));
        Assert.Equal("INVALID_INVOICE_PARTIES", Code(InvoiceSourceType.PLATFORM_SUBSCRIPTION, new(T1, PayerType.TENANT, T1, PayeeType.TENANT, T1)));
        Assert.Equal("INVALID_INVOICE_PARTIES", Code(InvoiceSourceType.MEMBERSHIP_FEE, new(T1, PayerType.TENANT, T1, PayeeType.TENANT, T1)));
        Assert.Equal("INVALID_INVOICE_PARTIES", Code(InvoiceSourceType.MEMBERSHIP_FEE, new(T1, PayerType.COMPANY, C1, PayeeType.TENANT, Guid.NewGuid())));
        Assert.Equal("INVALID_INVOICE_IDENTITY", Code((InvoiceSourceType)9, new(T1, PayerType.COMPANY, C1, PayeeType.TENANT, T1)));
        Assert.Equal("INVALID_INVOICE_IDENTITY", Code(InvoiceSourceType.EVENT_FEE, new(Guid.Empty, PayerType.COMPANY, C1, PayeeType.TENANT, T1)));
    }

    [Fact(DisplayName = "FN-055-01-TC13: Số lượng và đơn giá tại biên của dòng hóa đơn")]
    public void FN055_01_TC13_InvoiceRules_LineAmount_Boundaries()
    {
        Assert.Equal(250000.50m, InvoiceRules.LineAmount(1.5m, 166667m));
        Assert.Equal(0m, InvoiceRules.LineAmount(1m, 0m));
        Assert.Equal("INVALID_LINE_QUANTITY", Assert.Throws<InvoicePolicyException>(() => InvoiceRules.LineAmount(0m, 1000m)).Code);
        Assert.Equal("INVALID_LINE_QUANTITY", Assert.Throws<InvoicePolicyException>(() => InvoiceRules.LineAmount(1.00001m, 1000m)).Code);
        Assert.Equal("INVALID_LINE_UNIT_PRICE", Assert.Throws<InvoicePolicyException>(() => InvoiceRules.LineAmount(1m, 10.001m)).Code);
        Assert.Equal("INVALID_LINE_AMOUNT", Assert.Throws<InvoicePolicyException>(() => InvoiceRules.LineAmount(0.5m, 0.01m)).Code);
    }

    // ---------- FN-054-02 / FN-055-02 Quyền xem hóa đơn và đối soát ----------

    [Fact(DisplayName = "FN-054-02-TC09: AA bên trả gói nền tảng xem và mở thanh toán")]
    public void FN054_02_TC09_PaymentRules_Access_TenantPayer_AllowedForInitiation()
    {
        var ex = Record.Exception(() =>
        {
            PaymentRules.Access(Aa(T1), PlatformInvoice(), initiation: true);
            PaymentRules.Access(Owner(C1), MembershipInvoice(), initiation: true);
        });
        Assert.Null(ex);
    }

    [Fact(DisplayName = "FN-055-02-TC12: AA khác tenant, vai trò CUSTOM hoặc chưa đăng nhập xem hóa đơn")]
    public void FN055_02_TC12_PaymentRules_Access_OutsideScope_Forbidden()
    {
        Assert.Equal("PAYMENT_SCOPE_FORBIDDEN", Assert.Throws<BillingException>(() => PaymentRules.Access(Aa(Guid.NewGuid()), MembershipInvoice(), false)).Code);
        Assert.Equal("PAYMENT_SCOPE_FORBIDDEN", Assert.Throws<BillingException>(() => PaymentRules.Access(Aa(T1), MembershipInvoice(), true)).Code);
        Assert.Equal("PAYMENT_SCOPE_FORBIDDEN", Assert.Throws<BillingException>(() =>
            PaymentRules.Access(new BillingIdentity(Guid.NewGuid(), "BUSINESS_OWNER", "CUSTOM", "COMPANY", C1), MembershipInvoice(), false)).Code);
        Assert.Equal("PAYMENT_SCOPE_FORBIDDEN", Assert.Throws<BillingException>(() =>
            PaymentRules.Access(new BillingIdentity(Guid.NewGuid(), "SUPER_ADMIN", "SYSTEM", "PLATFORM", Guid.NewGuid()), MembershipInvoice(), false)).Code);
        Assert.Equal("UNAUTHENTICATED", Assert.Throws<BillingException>(() => PaymentRules.Access(null, MembershipInvoice(), false)).Code);
    }

    // ---------- FN-052-01 Kênh nhận tiền nền tảng ----------

    [Fact(DisplayName = "FN-052-01-TC11: Kênh PayOS hợp lệ và kênh sai mã hoặc sai loại")]
    public void FN052_01_TC11_ConfigurationRules_SupportedChannel_Variants()
    {
        PaymentChannel Channel(string code, PaymentChannelType type) => new()
        {
            PaymentChannelId = Guid.NewGuid(),
            ProviderCode = PaymentProvider.PAYOS,
            Code = code,
            DisplayName = "PayOS",
            ChannelType = type,
            Status = ActiveStatus.ACTIVE
        };

        Assert.True(ConfigurationRules.SupportedChannel(Channel("PAYOS", PaymentChannelType.ONLINE_GATEWAY)));
        Assert.False(ConfigurationRules.SupportedChannel(Channel("PAYOS_QR", PaymentChannelType.ONLINE_GATEWAY)));
        Assert.False(ConfigurationRules.SupportedChannel(Channel("PAYOS", (PaymentChannelType)7)));
    }

    [Fact(DisplayName = "FN-052-01-TC12: Khoảng hiệu lực mở, mặc định và không chồng lấn")]
    public void FN052_01_TC12_ConfigurationRules_PeriodAndOverlap_OpenEnded()
    {
        Assert.True(ConfigurationRules.Period(T0, null));
        Assert.False(ConfigurationRules.Period(default, null));
        Assert.True(ConfigurationRules.Overlaps(T0, null, T0.AddDays(-10), null));
        Assert.False(ConfigurationRules.Overlaps(T0, T0.AddDays(5), T0.AddDays(5), null));
        Assert.False(ConfigurationRules.Overlaps(T0.AddDays(5), null, T0, T0.AddDays(5)));
    }

    [Fact(DisplayName = "FN-052-01-TC13: Secret reference đúng scheme và đích nhận tiền")]
    public void FN052_01_TC13_ConfigurationRules_SecretAndDestination()
    {
        Assert.True(ConfigurationRules.SecretReference("vault://payos/platform-merchant"));
        Assert.True(ConfigurationRules.SecretReference("env://PAYOS_CHECKSUM_KEY"));
        Assert.False(ConfigurationRules.SecretReference("vault://user:pw@payos/key"));
        Assert.False(ConfigurationRules.SecretReference("secret://payos/key?version=2"));
        Assert.False(ConfigurationRules.SecretReference("https://payos.vn/key"));
        Assert.False(ConfigurationRules.SecretReference(null));
        Assert.True(ConfigurationRules.Destination("MERCHANT-0123456789"));
        Assert.False(ConfigurationRules.Destination("merchant-password-1"));
        Assert.False(ConfigurationRules.Destination("-bad"));
        Assert.True(ConfigurationRules.Verification(VerificationMethod.WEBHOOK));
    }

    // ---------- FN-053-01 Tài khoản nhận tiền hiệp hội ----------

    [Fact(DisplayName = "FN-053-01-TC06: Thiếu tenant, chưa đăng nhập hoặc vai trò CUSTOM cấu hình nhận tiền")]
    public void FN053_01_TC06_BillingActor_Association_InvalidContext_Throws()
    {
        var actor = new BillingActor();
        Assert.Equal("INVALID_TENANT_ID", Assert.Throws<BillingException>(() => actor.Association(Guid.Empty)).Code);
        Assert.Equal("UNAUTHENTICATED", Assert.Throws<BillingException>(() => actor.Association(T1)).Code);

        actor.SetVerifiedIdentity(new BillingIdentity(Guid.NewGuid(), "ASSOCIATION_ADMIN", "CUSTOM", "TENANT", T1));
        Assert.Equal("TENANT_ADMINISTRATION_FORBIDDEN", Assert.Throws<BillingException>(() => actor.Association(T1)).Code);
    }

    [Fact(DisplayName = "FN-053-01-TC07: Quyền đọc danh mục kênh thanh toán")]
    public void FN053_01_TC07_BillingActor_ChannelReader_Rules()
    {
        var actor = new BillingActor();
        Assert.Equal("UNAUTHENTICATED", Assert.Throws<BillingException>(() => actor.ChannelReader()).Code);

        actor.SetVerifiedIdentity(Sa()); actor.ChannelReader();
        actor.SetVerifiedIdentity(Aa(T1)); actor.ChannelReader();
        actor.SetVerifiedIdentity(Owner(C1));
        Assert.Equal("CHANNEL_ACCESS_FORBIDDEN", Assert.Throws<BillingException>(() => actor.ChannelReader()).Code);
    }
}
