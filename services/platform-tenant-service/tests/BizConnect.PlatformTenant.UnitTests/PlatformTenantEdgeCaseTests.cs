using BizConnect.PlatformTenant.Application.Abstractions;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Tenants;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Domain.Exceptions;
using Xunit;

namespace BizConnect.PlatformTenant.UnitTests;

// Bổ sung Report 5: nâng độ phủ nhánh ≥80% cho kỳ gói nền tảng, phiên bản giá, vòng đời hiệp hội và quyền tenant.
public class PlatformTenantEdgeCaseTests
{
    private static readonly DateTimeOffset T0 = new(2026, 10, 29, 3, 0, 0, TimeSpan.Zero);

    private sealed class Account(bool authenticated = true, bool superAdmin = false, Guid? tenant = null, params string[] permissions) : ICurrentAccount
    {
        public bool IsAuthenticated => authenticated;
        public bool IsSuperAdmin => superAdmin;
        public Guid? AccountId { get; } = Guid.NewGuid();
        public Guid? TenantId => tenant;
        public Guid? CompanyId => null;
        public IReadOnlyCollection<string> Roles => Array.Empty<string>();
        public IReadOnlyCollection<string> Permissions => permissions;
        public bool HasPermission(string permission) => permissions.Contains(permission);
    }

    private static TenantSubscription Paid(SubscriptionOperation op = SubscriptionOperation.INITIAL)
    {
        var sub = op == SubscriptionOperation.INITIAL
            ? TenantSubscription.CreateInitial(Guid.NewGuid(), Guid.NewGuid(), BillingPeriod.MONTHLY, T0)
            : TenantSubscription.CreateNext(Guid.NewGuid(), Guid.NewGuid(), BillingPeriod.MONTHLY, T0, T0, op);
        sub.ConfirmVerifiedPayment(Guid.NewGuid(), T0);
        return sub;
    }

    private static Tenant ActiveTenant()
    {
        var t = Tenant.CreatePending(Guid.NewGuid(), "HH_TEST", "Hiep hoi test", Guid.NewGuid(), T0);
        t.StartProvisioning(T0); t.Activate(T0);
        return t;
    }

    // ---------- FN-016-03 Đối soát, kích hoạt ngay hoặc hủy kỳ ----------

    [Fact(DisplayName = "FN-016-03-TC06: Kích hoạt lặp lại, kích hoạt kỳ tương lai bằng luồng khởi tạo hoặc kỳ đã hủy")]
    public void FN016_03_TC06_Subscription_Activate_Guards()
    {
        var sub = Paid();
        Assert.True(sub.Activate(T0, BillingPeriod.MONTHLY));
        Assert.False(sub.Activate(T0, BillingPeriod.MONTHLY));

        Assert.Throws<DomainValidationException>(() => Paid(SubscriptionOperation.RENEW).Activate(T0, BillingPeriod.MONTHLY));
        var cancelled = TenantSubscription.CreateInitial(Guid.NewGuid(), Guid.NewGuid(), BillingPeriod.MONTHLY, T0);
        cancelled.CancelUnpaidPurchase(T0);
        Assert.Throws<DomainValidationException>(() => cancelled.Activate(T0, BillingPeriod.MONTHLY));
    }

    [Fact(DisplayName = "FN-016-03-TC07: Áp dụng ngay kỳ chưa thanh toán, kỳ khởi tạo, kỳ đã áp dụng hoặc đã hủy")]
    public void FN016_03_TC07_Subscription_ActivatePaidReplacement_Guards()
    {
        Assert.Throws<DomainValidationException>(() => TenantSubscription.CreateNext(Guid.NewGuid(), Guid.NewGuid(), BillingPeriod.MONTHLY, T0, T0, SubscriptionOperation.RENEW)
            .ActivatePaidReplacement(T0, BillingPeriod.MONTHLY));
        Assert.Throws<DomainValidationException>(() => Paid().ActivatePaidReplacement(T0, BillingPeriod.MONTHLY));

        var renew = Paid(SubscriptionOperation.RENEW);
        Assert.True(renew.ActivatePaidReplacement(T0.AddDays(3), BillingPeriod.MONTHLY));
        Assert.Equal(T0.AddDays(3), renew.StartsAt);
        Assert.False(renew.ActivatePaidReplacement(T0.AddDays(4), BillingPeriod.MONTHLY));
        renew.EndForReplacement(T0.AddDays(5));
        Assert.Throws<DomainValidationException>(() => renew.ActivatePaidReplacement(T0.AddDays(6), BillingPeriod.MONTHLY));
    }

    [Fact(DisplayName = "FN-016-03-TC08: Hủy khoản mua chưa thanh toán, hủy lặp lại và kết thúc kỳ không hiệu lực")]
    public void FN016_03_TC08_Subscription_CancelUnpaid_And_EndForReplacement()
    {
        var unpaid = TenantSubscription.CreateInitial(Guid.NewGuid(), Guid.NewGuid(), BillingPeriod.YEARLY, T0);
        Assert.True(unpaid.CancelUnpaidPurchase(T0.AddHours(1)));
        Assert.Equal(TenantSubscriptionStatus.CANCELLED, unpaid.Status);
        Assert.Equal(T0.AddHours(1), unpaid.CancelledAt);
        Assert.False(unpaid.CancelUnpaidPurchase(T0.AddHours(2)));

        Assert.Throws<DomainValidationException>(() => Paid().CancelUnpaidPurchase(T0));
        Assert.Throws<DomainValidationException>(() => Paid().EndForReplacement(T0));
    }

    [Fact(DisplayName = "FN-016-03-TC09: Xác nhận thanh toán bằng hóa đơn khác, lặp lại hoặc khi kỳ đã hủy")]
    public void FN016_03_TC09_Subscription_ConfirmVerifiedPayment_Guards()
    {
        var invoice = Guid.NewGuid();
        var sub = TenantSubscription.CreateInitial(Guid.NewGuid(), Guid.NewGuid(), BillingPeriod.MONTHLY, T0);
        Assert.True(sub.ConfirmVerifiedPayment(invoice, T0));
        Assert.False(sub.ConfirmVerifiedPayment(invoice, T0.AddMinutes(1)));
        Assert.Throws<DomainValidationException>(() => sub.ConfirmVerifiedPayment(Guid.NewGuid(), T0));

        var cancelled = TenantSubscription.CreateInitial(Guid.NewGuid(), Guid.NewGuid(), BillingPeriod.MONTHLY, T0);
        cancelled.CancelUnpaidPurchase(T0);
        Assert.Throws<DomainValidationException>(() => cancelled.ConfirmVerifiedPayment(Guid.NewGuid(), T0));
    }

    // ---------- FN-012-02 Chọn gói khởi tạo ----------

    [Fact(DisplayName = "FN-012-02-TC03: Kỳ khởi tạo với chu kỳ thanh toán không hỗ trợ")]
    public void FN012_02_TC03_Subscription_CreateInitial_UndefinedPeriod_Throws()
    {
        Assert.Throws<DomainValidationException>(() => TenantSubscription.CreateInitial(Guid.NewGuid(), Guid.NewGuid(), (BillingPeriod)9, T0));
        Assert.Throws<DomainValidationException>(() => TenantSubscription.CreateInitial(Guid.Empty, Guid.NewGuid(), BillingPeriod.MONTHLY, T0));
    }

    [Fact(DisplayName = "FN-012-02-TC04: Kỳ khởi tạo theo tháng và theo năm tính đúng ngày kết thúc")]
    public void FN012_02_TC04_Subscription_CreateInitial_EndsAtByPeriod()
    {
        var monthly = TenantSubscription.CreateInitial(Guid.NewGuid(), Guid.NewGuid(), BillingPeriod.MONTHLY, T0);
        var yearly = TenantSubscription.CreateInitial(Guid.NewGuid(), Guid.NewGuid(), BillingPeriod.YEARLY, T0);

        Assert.Equal(TenantSubscription.CalculateEndsAt(T0, BillingPeriod.MONTHLY), monthly.EndsAt);
        Assert.Equal(TenantSubscription.CalculateEndsAt(T0, BillingPeriod.YEARLY), yearly.EndsAt);
        Assert.True(yearly.EndsAt > monthly.EndsAt);
        Assert.Equal(1, monthly.Version);
        Assert.Throws<DomainValidationException>(() => TenantSubscription.CalculateEndsAt(T0, (BillingPeriod)9));
    }

    // ---------- FN-015-02 Phiên bản giá và quyền lợi ----------

    [Fact(DisplayName = "FN-015-02-TC06: Số phiên bản, giá, ngày hiệu lực hoặc hạn mức không hợp lệ")]
    public void FN015_02_TC06_PlanVersion_Create_InvalidInputs_Throws()
    {
        var plan = Guid.NewGuid(); var quota = Guid.NewGuid();
        PlanVersion Make(int no = 1, decimal price = 1000000m, DateTimeOffset? from = null, IEnumerable<(Guid, decimal)>? quotas = null,
            BillingPeriod period = BillingPeriod.YEARLY) => PlanVersion.Create(plan, no, price, period, from ?? T0, null, T0, [], quotas ?? []);

        Assert.Throws<DomainValidationException>(() => Make(no: 0));
        Assert.Throws<DomainValidationException>(() => Make(price: -1m));
        Assert.Throws<DomainValidationException>(() => Make(from: default(DateTimeOffset)));
        Assert.Throws<DomainValidationException>(() => Make(quotas: [(quota, 10m), (quota, 20m)]));
        Assert.Throws<DomainValidationException>(() => Make(period: (BillingPeriod)9));
        Assert.Throws<DomainValidationException>(() => PlanVersion.Create(Guid.Empty, 1, 1m, BillingPeriod.MONTHLY, T0, null, T0, [], []));
        Assert.Equal(0m, Make(price: 0m).PriceAmount);
    }

    [Fact(DisplayName = "FN-015-02-TC07: Danh sách model AI hợp lệ, trùng hoặc sai mã")]
    public void FN015_02_TC07_PlanVersion_Create_AiModels()
    {
        PlanVersion Make(params PlanAiModel[] models) =>
            PlanVersion.Create(Guid.NewGuid(), 2, 2000000m, BillingPeriod.MONTHLY, T0, T0.AddYears(1), T0, [Guid.NewGuid()], [(Guid.NewGuid(), 100m)], models);

        var version = Make(new PlanAiModel("openai", "gpt-4.1-mini"), new PlanAiModel("google", "gemini-2.5-flash"));
        Assert.Contains("gpt-4.1-mini", version.AiModelPolicyJson);
        Assert.Single(version.Features);
        Assert.Throws<DomainValidationException>(() => Make(new PlanAiModel("openai", "gpt"), new PlanAiModel("openai", "gpt")));
        Assert.Throws<DomainValidationException>(() => Make(new PlanAiModel("open ai", "gpt")));
        Assert.Throws<DomainValidationException>(() => Make(new PlanAiModel("openai", "")));
    }

    // ---------- FN-018-01 Quyền truy cập tenant dùng cho hỗ trợ ----------

    [Fact(DisplayName = "FN-018-01-TC07: Quyền truy cập tenant theo trạng thái đăng nhập, quyền và tenant")]
    public void FN018_01_TC07_TenantAccessAuthorizer_Matrix()
    {
        var t1 = Guid.NewGuid();
        void Ensure(Account a, Guid tenant, string permission) => new TenantAccessAuthorizer(a).EnsureTenantAccess(tenant, permission);

        Ensure(new Account(superAdmin: true), t1, TenantPermissions.SupportRead);
        Ensure(new Account(tenant: t1, permissions: TenantPermissions.SupportCreate), t1, TenantPermissions.SupportCreate);
        Assert.Throws<ForbiddenException>(() => Ensure(new Account(authenticated: false, tenant: t1, permissions: TenantPermissions.SupportRead), t1, TenantPermissions.SupportRead));
        Assert.Throws<ForbiddenException>(() => Ensure(new Account(tenant: t1, permissions: TenantPermissions.SupportRead), Guid.Empty, TenantPermissions.SupportRead));
        Assert.Throws<ForbiddenException>(() => Ensure(new Account(superAdmin: true), t1, "TENANT_EVERYTHING"));
        Assert.Throws<ForbiddenException>(() => Ensure(new Account(tenant: t1, permissions: TenantPermissions.SupportRead), t1, TenantPermissions.SupportCreate));
    }

    // ---------- FN-018-03 Trao đổi yêu cầu hỗ trợ ----------

    [Fact(DisplayName = "FN-018-03-TC06: Trả lời yêu cầu đã giải quyết và bên nhận trả lời khi đang xử lý")]
    public void FN018_03_TC06_SupportRequest_Reply_ResolvedAndInProgress()
    {
        var request = SupportRequest.CreateForCompany(Guid.NewGuid(), Guid.NewGuid(), "Ho tro", "Chi tiet", T0);
        request.Reply(receiver: true);
        request.Reply(receiver: true);
        Assert.Equal(SupportRequestStatus.IN_PROGRESS, request.Status);

        request.Resolve(T0.AddHours(1), "Da xu ly");
        Assert.Throws<DomainValidationException>(() => request.Reply(receiver: false));
        Assert.Throws<DomainValidationException>(() => SupportRequest.CreateForCompany(Guid.Empty, Guid.NewGuid(), "Ho tro", "Chi tiet", T0));
    }

    // ---------- FN-012-03 / FN-013 Vòng đời hiệp hội ----------

    [Fact(DisplayName = "FN-012-03-TC06: Bắt đầu provisioning lặp lại hoặc khi đã ACTIVE")]
    public void FN012_03_TC06_Tenant_StartProvisioning_RepeatAndInvalid()
    {
        var tenant = Tenant.CreatePending(Guid.NewGuid(), "HH_P", "Hiep hoi P", Guid.NewGuid(), T0);
        Assert.True(tenant.StartProvisioning(T0));
        Assert.False(tenant.StartProvisioning(T0.AddMinutes(1)));
        Assert.Throws<DomainValidationException>(() => ActiveTenant().StartProvisioning(T0));
    }

    [Fact(DisplayName = "FN-013-02-TC06: Kích hoạt lại hiệp hội đang ACTIVE hoặc đang SUSPENDED")]
    public void FN013_02_TC06_Tenant_Reactivate_ActiveOrSuspended()
    {
        var active = ActiveTenant();
        Assert.False(active.Reactivate(Guid.NewGuid(), T0));
        active.Suspend(Guid.NewGuid(), "Kiem tra", T0);
        Assert.Throws<DomainValidationException>(() => active.Reactivate(Guid.NewGuid(), T0));
        Assert.Throws<DomainValidationException>(() => active.Suspend(Guid.NewGuid(), "Lan hai", T0));
        Assert.Throws<DomainValidationException>(() => ActiveTenant().Suspend(Guid.NewGuid(), "Ly do\u0001", T0));
    }

    [Fact(DisplayName = "FN-013-03-TC04: Bắt đầu đóng lặp lại, đóng từ SUSPENDED và đóng lại hiệp hội đã CLOSED")]
    public void FN013_03_TC04_Tenant_ClosingTransitions_RepeatAndInvalid()
    {
        var tenant = ActiveTenant();
        Assert.True(tenant.StartClosing(Guid.NewGuid(), T0));
        Assert.False(tenant.StartClosing(Guid.NewGuid(), T0));
        Assert.True(tenant.Close(Guid.NewGuid(), T0.AddDays(1)));
        Assert.False(tenant.Close(Guid.NewGuid(), T0.AddDays(2)));
        Assert.Equal(T0.AddDays(1), tenant.ClosedAt);

        var suspended = ActiveTenant();
        suspended.Suspend(Guid.NewGuid(), "Tam ngung", T0);
        Assert.Throws<DomainValidationException>(() => suspended.StartClosing(Guid.NewGuid(), T0));
    }
}
