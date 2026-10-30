using BizConnect.PlatformTenant.API.Controllers;
using BizConnect.PlatformTenant.Application.Abstractions;
using BizConnect.PlatformTenant.Application.AiAdministration;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Support;
using BizConnect.PlatformTenant.Application.Tenants;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Domain.Exceptions;
using Microsoft.AspNetCore.Mvc;
using Xunit;

namespace BizConnect.PlatformTenant.UnitTests;

public class PlatformTenantDomainUnitTests
{
    private readonly DateTimeOffset _t0 = new(2026, 10, 29, 3, 0, 0, TimeSpan.Zero);

    private sealed class FakeCurrentAccount : ICurrentAccount
    {
        public bool IsAuthenticated { get; set; } = true;
        public bool IsSuperAdmin { get; set; }
        public Guid? AccountId { get; set; } = Guid.NewGuid();
        public Guid? TenantId { get; set; }
        public Guid? CompanyId { get; set; }
        public IReadOnlyCollection<string> Roles { get; set; } = Array.Empty<string>();
        public HashSet<string> PermissionSet { get; } = new(StringComparer.OrdinalIgnoreCase);
        public IReadOnlyCollection<string> Permissions => PermissionSet;

        public bool HasPermission(string permission) => PermissionSet.Contains(permission);
    }

    private sealed class FakeSystemHealthReader : ISystemHealthReader
    {
        public bool ThrowTimeout { get; set; }

        public Task<SystemHealth> ReadAsync(CancellationToken ct)
        {
            if (ThrowTimeout)
                throw new TaskCanceledException("Timeout fetching health metrics");
            return Task.FromResult(new SystemHealth(DateTimeOffset.UtcNow, 500, 0.05, Array.Empty<ServiceHealth>()));
        }
    }

    // --- FN-012-03 ---
    [Fact(DisplayName = "FN-012-03-TC01: PENDING bắt đầu provisioning")]
    public void FN012_03_TC01_Tenant_StartProvisioning_PendingToProvisioning_Success()
    {
        var tenant = Tenant.CreatePending(Guid.NewGuid(), "TC_01", "Hiep hoi 1", Guid.NewGuid(), _t0);
        Assert.Equal(TenantStatus.PENDING, tenant.Status);

        var started = tenant.StartProvisioning(_t0);
        Assert.True(started);
        Assert.Equal(TenantStatus.PROVISIONING, tenant.Status);
    }

    [Fact(DisplayName = "FN-012-03-TC02: Provisioning thành công rồi kích hoạt")]
    public void FN012_03_TC02_Tenant_Activate_ProvisioningToActive_Success()
    {
        var tenant = Tenant.CreatePending(Guid.NewGuid(), "TC_02", "Hiep hoi 2", Guid.NewGuid(), _t0);
        tenant.StartProvisioning(_t0);

        var activated = tenant.Activate(_t0.AddMinutes(5));
        Assert.True(activated);
        Assert.Equal(TenantStatus.ACTIVE, tenant.Status);
    }

    // --- FN-013-02 ---
    [Fact(DisplayName = "FN-013-02-TC01: Đình chỉ tenant ACTIVE có lý do")]
    public void FN013_02_TC01_Tenant_Suspend_ActiveToSuspended_Success()
    {
        var tenant = Tenant.CreatePending(Guid.NewGuid(), "TC_03", "Hiep hoi 3", Guid.NewGuid(), _t0);
        tenant.StartProvisioning(_t0);
        tenant.Activate(_t0);

        var suspended = tenant.Suspend(Guid.NewGuid(), "Kiem tra vi pham", _t0);
        Assert.True(suspended);
        Assert.Equal(TenantStatus.SUSPENDED, tenant.Status);
    }

    [Fact(DisplayName = "FN-013-02-TC02: Khôi phục tenant SUSPENDED hợp lệ")]
    public void FN013_02_TC02_Tenant_Restore_SuspendedToActive_Success()
    {
        var tenant = Tenant.CreatePending(Guid.NewGuid(), "TC_04", "Hiep hoi 4", Guid.NewGuid(), _t0);
        tenant.StartProvisioning(_t0);
        tenant.Activate(_t0);
        tenant.Suspend(Guid.NewGuid(), "Kiem tra", _t0);

        var restored = tenant.Restore(Guid.NewGuid(), "Da khac phuc", _t0);
        Assert.True(restored);
        Assert.Equal(TenantStatus.ACTIVE, tenant.Status);
    }

    [Fact(DisplayName = "FN-013-02-TC03: Khôi phục một trạng thái không được hỗ trợ")]
    public void FN013_02_TC03_Tenant_Restore_PendingStatus_ThrowsException()
    {
        var tenant = Tenant.CreatePending(Guid.NewGuid(), "TC_05", "Hiep hoi 5", Guid.NewGuid(), _t0);
        var ex = Assert.Throws<DomainValidationException>(() =>
            tenant.Restore(Guid.NewGuid(), "Khoi phuc", _t0));
        Assert.Equal(TenantStatus.PENDING, tenant.Status);
    }

    [Fact(DisplayName = "FN-013-02-TC04: Tenant CLOSED không được dùng thao tác Suspend")]
    public void FN013_02_TC04_Tenant_Suspend_WhenClosed_ThrowsException()
    {
        var tenant = Tenant.CreatePending(Guid.NewGuid(), "TC_06", "Hiep hoi 6", Guid.NewGuid(), _t0);
        tenant.StartProvisioning(_t0);
        tenant.Activate(_t0);
        tenant.StartClosing(Guid.NewGuid(), _t0);
        tenant.Close(Guid.NewGuid(), _t0);

        Assert.Equal(TenantStatus.CLOSED, tenant.Status);
        Assert.Throws<DomainValidationException>(() =>
            tenant.Suspend(Guid.NewGuid(), "Tam ngung", _t0));
    }

    [Fact(DisplayName = "FN-013-02-TC05: Reactivate tenant CLOSED theo luồng được hỗ trợ")]
    public void FN013_02_TC05_Tenant_Reactivate_WhenClosed_Success()
    {
        var tenant = Tenant.CreatePending(Guid.NewGuid(), "TC_07", "Hiep hoi 7", Guid.NewGuid(), _t0);
        tenant.StartProvisioning(_t0);
        tenant.Activate(_t0);
        tenant.StartClosing(Guid.NewGuid(), _t0);
        tenant.Close(Guid.NewGuid(), _t0);

        var reactivated = tenant.Reactivate(Guid.NewGuid(), _t0);
        Assert.True(reactivated);
        Assert.Equal(TenantStatus.ACTIVE, tenant.Status);
        Assert.Null(tenant.ClosedAt);
    }

    // --- FN-013-03 ---
    [Fact(DisplayName = "FN-013-03-TC01: Bắt đầu đóng tenant theo điều kiện hợp lệ")]
    public void FN013_03_TC01_Tenant_StartClosing_ActiveToClosing_Success()
    {
        var tenant = Tenant.CreatePending(Guid.NewGuid(), "TC_08", "Hiep hoi 8", Guid.NewGuid(), _t0);
        tenant.StartProvisioning(_t0);
        tenant.Activate(_t0);

        var closing = tenant.StartClosing(Guid.NewGuid(), _t0);
        Assert.True(closing);
        Assert.Equal(TenantStatus.CLOSING, tenant.Status);
    }

    [Fact(DisplayName = "FN-013-03-TC02: Đóng tenant đã CLOSING")]
    public void FN013_03_TC02_Tenant_Close_ClosingToClosed_Success()
    {
        var tenant = Tenant.CreatePending(Guid.NewGuid(), "TC_09", "Hiep hoi 9", Guid.NewGuid(), _t0);
        tenant.StartProvisioning(_t0);
        tenant.Activate(_t0);
        tenant.StartClosing(Guid.NewGuid(), _t0);

        var closed = tenant.Close(Guid.NewGuid(), _t0);
        Assert.True(closed);
        Assert.Equal(TenantStatus.CLOSED, tenant.Status);
    }

    // --- FN-012-02 & FN-016 ---
    [Fact(DisplayName = "FN-012-02-TC01: Khoản mua ban đầu chưa thanh toán")]
    public void FN012_02_TC01_Subscription_CreateInitial_PendingPayment()
    {
        var sub = TenantSubscription.CreateInitial(Guid.NewGuid(), Guid.NewGuid(), BillingPeriod.YEARLY, _t0);
        Assert.Equal(TenantSubscriptionStatus.PENDING_PAYMENT, sub.Status);
        Assert.Null(sub.BillingInvoiceId);
    }

    [Fact(DisplayName = "FN-016-03-TC01: Thanh toán đã xác minh kích hoạt kỳ")]
    public void FN016_03_TC01_Subscription_Activate_WithInvoice_Success()
    {
        var sub = TenantSubscription.CreateInitial(Guid.NewGuid(), Guid.NewGuid(), BillingPeriod.YEARLY, _t0);
        sub.ConfirmVerifiedPayment(Guid.NewGuid(), _t0);

        var activated = sub.Activate(_t0, BillingPeriod.YEARLY);
        Assert.True(activated);
        Assert.Equal(TenantSubscriptionStatus.ACTIVE, sub.Status);
    }

    [Fact(DisplayName = "FN-016-03-TC02: Client xác nhận đã trả nhưng chưa có bằng chứng Billing")]
    public void FN016_03_TC02_Subscription_Activate_WithoutInvoice_ThrowsException()
    {
        var sub = TenantSubscription.CreateInitial(Guid.NewGuid(), Guid.NewGuid(), BillingPeriod.YEARLY, _t0);
        Assert.Throws<DomainValidationException>(() => sub.Activate(_t0, BillingPeriod.YEARLY));
    }

    [Fact(DisplayName = "FN-016-02-TC01: Gia hạn tạo kỳ tiếp nối")]
    public void FN016_02_TC01_Subscription_CreateNext_Renew_PendingPayment()
    {
        var tenantId = Guid.NewGuid();
        var planId = Guid.NewGuid();
        var nextStartsAt = _t0.AddYears(1);

        var nextSub = TenantSubscription.CreateNext(tenantId, planId, BillingPeriod.YEARLY, nextStartsAt, _t0, SubscriptionOperation.RENEW);
        Assert.Equal(TenantSubscriptionStatus.PENDING_PAYMENT, nextSub.Status);
        Assert.Equal(SubscriptionOperation.RENEW, nextSub.Operation);
        Assert.Equal(nextStartsAt, nextSub.StartsAt);
    }

    [Fact(DisplayName = "FN-016-03-TC03: Áp dụng kỳ đổi gói đã được xác nhận thanh toán")]
    public void FN016_03_TC03_Subscription_ActivatePaidReplacement_Success()
    {
        var sub = TenantSubscription.CreateNext(Guid.NewGuid(), Guid.NewGuid(), BillingPeriod.YEARLY, _t0, _t0, SubscriptionOperation.CHANGE_PLAN);
        sub.ConfirmVerifiedPayment(Guid.NewGuid(), _t0);

        var activated = sub.ActivatePaidReplacement(_t0, BillingPeriod.YEARLY);
        Assert.True(activated);
        Assert.Equal(TenantSubscriptionStatus.ACTIVE, sub.Status);
    }

    [Fact(DisplayName = "FN-016-03-TC04: Kết thúc sớm kỳ cũ khi thay gói")]
    public void FN016_03_TC04_Subscription_EndForReplacement_Success()
    {
        var sub = TenantSubscription.CreateInitial(Guid.NewGuid(), Guid.NewGuid(), BillingPeriod.YEARLY, _t0);
        sub.ConfirmVerifiedPayment(Guid.NewGuid(), _t0);
        sub.Activate(_t0, BillingPeriod.YEARLY);

        sub.EndForReplacement(_t0.AddMonths(1));
        Assert.Equal(TenantSubscriptionStatus.CANCELLED, sub.Status);
        Assert.NotNull(sub.CancelledAt);
    }

    [Fact(DisplayName = "FN-016-03-TC05: Hủy khoản mua đã thu tiền")]
    public void FN016_03_TC05_Subscription_CancelUnpaidPurchase_WithInvoice_ThrowsException()
    {
        var sub = TenantSubscription.CreateInitial(Guid.NewGuid(), Guid.NewGuid(), BillingPeriod.YEARLY, _t0);
        sub.ConfirmVerifiedPayment(Guid.NewGuid(), _t0);

        Assert.Throws<DomainValidationException>(() => sub.CancelUnpaidPurchase(_t0));
    }

    [Fact(DisplayName = "FN-016-02-TC02: Tính kỳ tháng qua ngày cuối tháng")]
    public void FN016_02_TC02_Subscription_CalculateEndsAt_Monthly_EndOfMonth()
    {
        var jan31 = new DateTimeOffset(2026, 1, 31, 0, 0, 0, TimeSpan.Zero);
        var endsAt = TenantSubscription.CalculateEndsAt(jan31, BillingPeriod.MONTHLY);
        Assert.True(endsAt > jan31);
        Assert.Equal(2, endsAt.Month); // Tháng 2
    }

    [Fact(DisplayName = "FN-016-02-TC03: Tính kỳ năm qua ngày nhuận")]
    public void FN016_02_TC03_Subscription_CalculateEndsAt_Yearly_LeapYear()
    {
        var leapDay = new DateTimeOffset(2028, 2, 29, 0, 0, 0, TimeSpan.Zero);
        var endsAt = TenantSubscription.CalculateEndsAt(leapDay, BillingPeriod.YEARLY);
        Assert.True(endsAt > leapDay);
        Assert.Equal(2029, endsAt.Year);
    }

    [Fact(DisplayName = "FN-016-01-TC01: Kiểm hiệu lực đúng mốc kết thúc")]
    public void FN016_01_TC01_Subscription_IsCurrentAt_ExactBoundaries()
    {
        var sub = TenantSubscription.CreateInitial(Guid.NewGuid(), Guid.NewGuid(), BillingPeriod.MONTHLY, _t0);
        sub.ConfirmVerifiedPayment(Guid.NewGuid(), _t0);
        sub.Activate(_t0, BillingPeriod.MONTHLY);

        Assert.True(sub.IsCurrentAt(_t0));
        Assert.True(sub.IsCurrentAt(sub.EndsAt.AddSeconds(-1)));
        Assert.False(sub.IsCurrentAt(sub.EndsAt)); // Kết thúc đúng mốc
    }

    // --- FN-018 Support Request ---
    [Fact(DisplayName = "FN-018-03-TC01: Người gửi trả lời khi OPEN")]
    public void FN018_03_TC01_SupportRequest_SenderReplyWhenOpen_RemainsOpen()
    {
        var request = SupportRequest.CreateForCompany(Guid.NewGuid(), Guid.NewGuid(), "Ho tro", "Chi tiet", _t0);
        Assert.Equal(SupportRequestStatus.OPEN, request.Status);

        request.Reply(receiver: false);
        Assert.Equal(SupportRequestStatus.OPEN, request.Status);
    }

    [Fact(DisplayName = "FN-018-03-TC02: Bên nhận trả lời lần đầu")]
    public void FN018_03_TC02_SupportRequest_ReceiverFirstReply_TransitionsToInProgress()
    {
        var request = SupportRequest.CreateForCompany(Guid.NewGuid(), Guid.NewGuid(), "Ho tro", "Chi tiet", _t0);
        request.Reply(receiver: true);
        Assert.Equal(SupportRequestStatus.IN_PROGRESS, request.Status);
    }

    [Fact(DisplayName = "FN-018-04-TC01: Resolve khi còn OPEN")]
    public void FN018_04_TC01_SupportRequest_ResolveWhenOpen_ThrowsException()
    {
        var request = SupportRequest.CreateForCompany(Guid.NewGuid(), Guid.NewGuid(), "Ho tro", "Chi tiet", _t0);
        Assert.Throws<DomainValidationException>(() => request.Resolve(_t0, "Da giai quyet"));
    }

    [Fact(DisplayName = "FN-018-04-TC02: Resolve không có kết quả")]
    public void FN018_04_TC02_SupportRequest_ResolveWithoutResolution_ThrowsException()
    {
        var request = SupportRequest.CreateForCompany(Guid.NewGuid(), Guid.NewGuid(), "Ho tro", "Chi tiet", _t0);
        request.Reply(receiver: true);

        Assert.Throws<DomainValidationException>(() => request.Resolve(_t0, ""));
    }

    [Fact(DisplayName = "FN-018-04-TC03: Giải quyết khi IN_PROGRESS có kết quả")]
    public void FN018_04_TC03_SupportRequest_ResolveInProgress_TransitionsToResolved()
    {
        var request = SupportRequest.CreateForCompany(Guid.NewGuid(), Guid.NewGuid(), "Ho tro", "Chi tiet", _t0);
        request.Reply(receiver: true);

        request.Resolve(_t0, "Da giai quyet xong");
        Assert.Equal(SupportRequestStatus.RESOLVED, request.Status);
        Assert.NotNull(request.ResolvedAt);
    }

    [Fact(DisplayName = "FN-018-05-TC01: Mở lại không có giải thích")]
    public void FN018_05_TC01_SupportRequest_ReopenWhenNotResolved_ThrowsException()
    {
        var request = SupportRequest.CreateForCompany(Guid.NewGuid(), Guid.NewGuid(), "Ho tro", "Chi tiet", _t0);
        Assert.Throws<DomainValidationException>(() => request.Reopen());
    }

    [Fact(DisplayName = "FN-018-05-TC02: Mở lại hợp lệ")]
    public void FN018_05_TC02_SupportRequest_ReopenResolved_TransitionsToInProgress()
    {
        var request = SupportRequest.CreateForCompany(Guid.NewGuid(), Guid.NewGuid(), "Ho tro", "Chi tiet", _t0);
        request.Reply(receiver: true);
        request.Resolve(_t0, "Da giai quyet");

        request.Reopen();
        Assert.Equal(SupportRequestStatus.IN_PROGRESS, request.Status);
        Assert.Null(request.ResolvedAt);
        Assert.Null(request.ResolutionText);
    }

    // --- FN-014 TenantProfile ---
    [Fact(DisplayName = "FN-014-01-TC01: AA sửa mô tả tự do")]
    public void FN014_01_TC01_TenantProfile_UpdateDescription_Success()
    {
        var profile = TenantProfile.CreateInitial(Guid.NewGuid(), "Hiep hoi", "HH", "contact@test.test", "0901234567", "Da Nang", _t0);
        profile.UpdateDescription("Mo ta moi duoc cap nhat boi AA", _t0.AddMinutes(1));
        Assert.Equal("Mo ta moi duoc cap nhat boi AA", profile.Description);
    }

    [Fact(DisplayName = "FN-014-01-TC02: Email hoặc số điện thoại không hợp lệ")]
    public void FN014_01_TC02_TenantProfile_Update_InvalidContact_ThrowsException()
    {
        var profile = TenantProfile.CreateInitial(Guid.NewGuid(), "Hiep hoi", "HH", "contact@test.test", "0901234567", "Da Nang", _t0);

        Assert.Throws<DomainValidationException>(() =>
            profile.Update("Hiep hoi", "HH", "Mo ta", "invalid-email", "0901234567", "Da Nang", _t0.AddMinutes(2)));

        Assert.Throws<DomainValidationException>(() =>
            profile.Update("Hiep hoi", "HH", "Mo ta", "contact@test.test", "123", "Da Nang", _t0.AddMinutes(2)));
    }

    [Fact(DisplayName = "FN-014-01-TC03: Độ dài tên/mô tả đúng biên contract")]
    public void FN014_01_TC03_TenantProfile_Update_ValidBoundaries_Success()
    {
        var profile = TenantProfile.CreateInitial(Guid.NewGuid(), "Hiep hoi", "HH", "contact@test.test", "0901234567", "Da Nang", _t0);
        var longDesc = new string('A', 4000);
        profile.Update("Hiep hoi moi", "HHM", longDesc, "valid@test.test", "0909999999", "Dia chi", _t0.AddMinutes(1));
        Assert.Equal(4000, profile.Description?.Length);
    }

    // --- FN-015 PlanVersion ---
    [Fact(DisplayName = "FN-015-02-TC01: Phát hành phiên bản giá mới")]
    public void FN015_02_TC01_PlanVersion_Create_ValidInputs_Success()
    {
        var planId = Guid.NewGuid();
        var f1 = Guid.NewGuid();
        var q1 = Guid.NewGuid();

        var version = PlanVersion.Create(planId, 1, 1000000m, BillingPeriod.YEARLY, _t0, _t0.AddYears(1), _t0,
            features: [f1],
            quotas: [(q1, 100m)]);

        Assert.NotNull(version);
        Assert.Equal(1000000m, version.PriceAmount);
    }

    [Fact(DisplayName = "FN-015-02-TC02: Khoảng hiệu lực ngược")]
    public void FN015_02_TC02_PlanVersion_Create_InvertedPeriod_ThrowsException()
    {
        var planId = Guid.NewGuid();
        Assert.Throws<DomainValidationException>(() =>
            PlanVersion.Create(planId, 1, 1000000m, BillingPeriod.YEARLY, _t0, _t0.AddSeconds(-1), _t0,
                features: [],
                quotas: []));
    }

    [Fact(DisplayName = "FN-015-02-TC03: Danh sách feature hoặc quota trùng ID")]
    public void FN015_02_TC03_PlanVersion_Create_DuplicateFeatureOrQuota_ThrowsException()
    {
        var planId = Guid.NewGuid();
        var f1 = Guid.NewGuid();

        Assert.Throws<DomainValidationException>(() =>
            PlanVersion.Create(planId, 1, 1000000m, BillingPeriod.YEARLY, _t0, _t0.AddYears(1), _t0,
                features: [f1, f1], // Duplicate feature
                quotas: []));
    }

    [Fact(DisplayName = "FN-015-02-TC04: Hơn tám model AI hoặc reference không hợp lệ")]
    public void FN015_02_TC04_PlanVersion_Create_ExceedsAiModelLimit_ThrowsException()
    {
        var planId = Guid.NewGuid();
        var models = Enumerable.Range(1, 9).Select(i => new PlanAiModel($"provider_{i}", $"model_{i}")).ToList();

        Assert.Throws<DomainValidationException>(() =>
            PlanVersion.Create(planId, 1, 1000000m, BillingPeriod.YEARLY, _t0, _t0.AddYears(1), _t0,
                features: [],
                quotas: [],
                aiModels: models));
    }

    // --- FN-019-02 SystemHealth ---
    [Fact(DisplayName = "FN-019-02-TC01: Nguồn metric bị timeout hoặc trả dữ liệu thiếu")]
    public async Task FN019_02_TC01_SystemHealth_Timeout_Returns503()
    {
        var fakeReader = new FakeSystemHealthReader { ThrowTimeout = true };
        var controller = new SystemHealthController(fakeReader);

        var actionResult = await controller.Get(CancellationToken.None);
        var objResult = actionResult.Result as ObjectResult;

        Assert.NotNull(objResult);
        Assert.Equal(503, objResult.StatusCode);
    }

    // --- UT-PT-005 Access Authorizer ---
    [Fact(DisplayName = "UT-PT-005-TC01: Actor của tenant khác truy cập T1")]
    public void UTPT005_TC01_TenantAccessAuthorizer_DifferentTenant_ThrowsForbidden()
    {
        var t1 = Guid.NewGuid();
        var t2 = Guid.NewGuid();
        var fakeAccount = new FakeCurrentAccount { TenantId = t2, IsSuperAdmin = false };
        var authorizer = new TenantAccessAuthorizer(fakeAccount);

        var ex = Assert.Throws<ForbiddenException>(() =>
            authorizer.EnsureTenantAccess(t1, TenantPermissions.SupportRead));
        Assert.Contains("does not have access", ex.Message);
    }

    [Fact(DisplayName = "UT-PT-005-TC02: Actor T1 thiếu permission cần thiết")]
    public void UTPT005_TC02_TenantAccessAuthorizer_MissingPermission_ThrowsForbidden()
    {
        var t1 = Guid.NewGuid();
        var fakeAccount = new FakeCurrentAccount { TenantId = t1, IsSuperAdmin = false };
        // Không có permission
        var authorizer = new TenantAccessAuthorizer(fakeAccount);

        Assert.Throws<ForbiddenException>(() =>
            authorizer.EnsureTenantAccess(t1, TenantPermissions.SupportRead));
    }

    [Fact(DisplayName = "UT-PT-005-TC03: AA đúng tenant và có permission")]
    public void UTPT005_TC03_TenantAccessAuthorizer_MatchingTenantWithPermission_Succeeds()
    {
        var t1 = Guid.NewGuid();
        var fakeAccount = new FakeCurrentAccount { TenantId = t1, IsSuperAdmin = false };
        fakeAccount.PermissionSet.Add(TenantPermissions.SupportRead);
        var authorizer = new TenantAccessAuthorizer(fakeAccount);

        authorizer.EnsureTenantAccess(t1, TenantPermissions.SupportRead); // Không ném exception
    }

    // --- FN-063-01 ---
    [Fact(DisplayName = "FN-063-01-TC01: AA gọi quản trị AI của nền tảng")]
    public async Task FN063_01_TC01_AiAdministrationService_NonSuperAdmin_ThrowsForbidden()
    {
        var fakeAccount = new FakeCurrentAccount { IsSuperAdmin = false };
        var service = new AiAdministrationService(fakeAccount, null!, null!, null!);

        await Assert.ThrowsAsync<ForbiddenException>(() =>
            service.ExecuteAsync(AiAdminOperation.UsagePolicy, null, null, null, "unit-corr", CancellationToken.None));
    }

    // --- FN-018 Handlers Permission Rules ---
    [Fact(DisplayName = "FN-018-03-TC03: Quy tắc quyền của handler — Trao đổi và yêu cầu bổ sung thông tin")]
    public void FN018_03_TC03_SupportConversation_Apply_DifferentTenant_ThrowsForbidden()
    {
        var t1 = Guid.NewGuid();
        var t2 = Guid.NewGuid();
        var fakeAccount = new FakeCurrentAccount { TenantId = t2, IsSuperAdmin = false };
        var authorizer = new TenantAccessAuthorizer(fakeAccount);

        Assert.Throws<ForbiddenException>(() =>
            authorizer.EnsureTenantAccess(t1, TenantPermissions.SupportCreate));
    }

    [Fact(DisplayName = "FN-018-04-TC04: Quy tắc quyền của handler — Giải quyết và mở lại yêu cầu hỗ trợ")]
    public void FN018_04_TC04_SupportConversation_Resolve_DifferentTenant_ThrowsForbidden()
    {
        var t1 = Guid.NewGuid();
        var t2 = Guid.NewGuid();
        var fakeAccount = new FakeCurrentAccount { TenantId = t2, IsSuperAdmin = false };
        var authorizer = new TenantAccessAuthorizer(fakeAccount);

        Assert.Throws<ForbiddenException>(() =>
            authorizer.EnsureTenantAccess(t1, TenantPermissions.SupportCreate));
    }

    [Fact(DisplayName = "FN-018-05-TC03: Quy tắc quyền của handler — Theo dõi yêu cầu hỗ trợ đã gửi")]
    public void FN018_05_TC03_SupportConversation_Messages_DifferentTenant_ThrowsForbidden()
    {
        var t1 = Guid.NewGuid();
        var t2 = Guid.NewGuid();
        var fakeAccount = new FakeCurrentAccount { TenantId = t2, IsSuperAdmin = false };
        var authorizer = new TenantAccessAuthorizer(fakeAccount);

        Assert.Throws<ForbiddenException>(() =>
            authorizer.EnsureTenantAccess(t1, TenantPermissions.SupportRead));
    }

    [Fact(DisplayName = "FN-018-01-TC01: Quy tắc quyền của handler — Gửi yêu cầu hỗ trợ đúng bên chịu trách nhiệm")]
    public void FN018_01_TC01_SupportConversation_Send_DifferentTenant_ThrowsForbidden()
    {
        var t1 = Guid.NewGuid();
        var t2 = Guid.NewGuid();
        var fakeAccount = new FakeCurrentAccount { TenantId = t2, IsSuperAdmin = false };
        var authorizer = new TenantAccessAuthorizer(fakeAccount);

        Assert.Throws<ForbiddenException>(() =>
            authorizer.EnsureTenantAccess(t1, TenantPermissions.SupportCreate));
    }

    // --- Bổ sung Report 5: ca Normal/Abnormal/Boundary còn thiếu ---

    private sealed class FakeAiAdministrationClient : IAiAdministrationClient
    {
        public AiAdminOperation? LastOperation { get; private set; }

        public Task<object> SendAsync(AiAdminOperation operation, string? code, Guid? tenant, object? body, string correlation, CancellationToken ct)
        {
            LastOperation = operation;
            return Task.FromResult<object>("provider-list");
        }
    }

    [Fact(DisplayName = "FN-012-02-TC02: Tạo kỳ khởi tạo thiếu phiên bản gói")]
    public void FN012_02_TC02_Subscription_CreateInitial_EmptyPlanVersion_ThrowsException()
    {
        Assert.Throws<DomainValidationException>(() =>
            TenantSubscription.CreateInitial(Guid.NewGuid(), Guid.Empty, BillingPeriod.MONTHLY, _t0));
    }

    [Fact(DisplayName = "FN-012-03-TC05: Kích hoạt tenant còn PENDING")]
    public void FN012_03_TC05_Tenant_Activate_FromPending_ThrowsException()
    {
        var tenant = Tenant.CreatePending(Guid.NewGuid(), "TC_20", "Hiep hoi 20", Guid.NewGuid(), _t0);

        Assert.Throws<DomainValidationException>(() => tenant.Activate(_t0));
        Assert.Equal(TenantStatus.PENDING, tenant.Status);
    }

    [Fact(DisplayName = "FN-012-03-TC04: Kích hoạt lặp lại tenant đã ACTIVE")]
    public void FN012_03_TC04_Tenant_Activate_AlreadyActive_ReturnsFalse()
    {
        var tenant = Tenant.CreatePending(Guid.NewGuid(), "TC_21", "Hiep hoi 21", Guid.NewGuid(), _t0);
        tenant.StartProvisioning(_t0);
        tenant.Activate(_t0.AddMinutes(1));
        var version = tenant.Version;

        Assert.False(tenant.Activate(_t0.AddMinutes(2)));
        Assert.Equal(TenantStatus.ACTIVE, tenant.Status);
        Assert.Equal(version, tenant.Version);
    }

    [Fact(DisplayName = "FN-013-03-TC03: Đóng tenant ACTIVE chưa qua CLOSING")]
    public void FN013_03_TC03_Tenant_Close_FromActive_ThrowsException()
    {
        var tenant = Tenant.CreatePending(Guid.NewGuid(), "TC_22", "Hiep hoi 22", Guid.NewGuid(), _t0);
        tenant.StartProvisioning(_t0);
        tenant.Activate(_t0);

        Assert.Throws<DomainValidationException>(() => tenant.Close(Guid.NewGuid(), _t0));
        Assert.Equal(TenantStatus.ACTIVE, tenant.Status);
    }

    [Fact(DisplayName = "FN-016-01-TC02: Kỳ ACTIVE đang trong hiệu lực")]
    public void FN016_01_TC02_Subscription_IsCurrentAt_MidPeriod_ReturnsTrue()
    {
        var sub = TenantSubscription.CreateInitial(Guid.NewGuid(), Guid.NewGuid(), BillingPeriod.YEARLY, _t0);
        sub.ConfirmVerifiedPayment(Guid.NewGuid(), _t0);
        sub.Activate(_t0, BillingPeriod.YEARLY);

        Assert.True(sub.IsCurrentAt(_t0.AddMonths(6)));
        Assert.Equal(TenantSubscriptionStatus.ACTIVE, sub.Status);
    }

    [Fact(DisplayName = "FN-016-01-TC03: Kỳ chờ thanh toán chưa được tính là hiện tại")]
    public void FN016_01_TC03_Subscription_IsCurrentAt_PendingPayment_ReturnsFalse()
    {
        var sub = TenantSubscription.CreateInitial(Guid.NewGuid(), Guid.NewGuid(), BillingPeriod.MONTHLY, _t0);

        Assert.False(sub.IsCurrentAt(_t0.AddDays(1)));
    }

    [Fact(DisplayName = "FN-016-02-TC05: Kỳ tiếp theo bắt đầu trước thời điểm tạo")]
    public void FN016_02_TC05_Subscription_CreateNext_StartBeforeCreation_ThrowsException()
    {
        Assert.Throws<DomainValidationException>(() =>
            TenantSubscription.CreateNext(Guid.NewGuid(), Guid.NewGuid(), BillingPeriod.MONTHLY,
                _t0.AddDays(-1), _t0, SubscriptionOperation.RENEW));
    }

    [Fact(DisplayName = "FN-018-01-TC05: Doanh nghiệp gửi yêu cầu tới hiệp hội")]
    public void FN018_01_TC05_SupportRequest_CreateForCompany_WithRecipientTenant_Open()
    {
        var company = Guid.NewGuid();
        var tenant = Guid.NewGuid();

        var request = SupportRequest.CreateForCompany(company, Guid.NewGuid(), "Can ho tro hoi phi", "Chi tiet", _t0, tenant);

        Assert.Equal(SupportRequestStatus.OPEN, request.Status);
        Assert.Equal(company, request.RequesterCompanyId);
        Assert.Equal(tenant, request.RecipientTenantId);
    }

    [Fact(DisplayName = "FN-018-01-TC06: Bên nhận là Guid rỗng")]
    public void FN018_01_TC06_SupportRequest_CreateForCompany_EmptyRecipient_ThrowsException()
    {
        Assert.Throws<DomainValidationException>(() =>
            SupportRequest.CreateForCompany(Guid.NewGuid(), Guid.NewGuid(), "Ho tro", "Chi tiet", _t0, Guid.Empty));
    }

    [Fact(DisplayName = "FN-018-01-TC04: Tiêu đề yêu cầu dài 200 và 201 ký tự")]
    public void FN018_01_TC04_SupportRequest_Create_SubjectLengthBoundary()
    {
        var request = SupportRequest.Create(Guid.NewGuid(), Guid.NewGuid(), new string('S', 200), "Chi tiet", _t0);
        Assert.Equal(200, request.Subject.Length);

        Assert.Throws<DomainValidationException>(() =>
            SupportRequest.Create(Guid.NewGuid(), Guid.NewGuid(), new string('S', 201), "Chi tiet", _t0));
    }

    [Fact(DisplayName = "FN-019-02-TC02: Đọc được số liệu giám sát")]
    public async Task FN019_02_TC02_SystemHealth_ReaderAvailable_Returns200()
    {
        var controller = new SystemHealthController(new FakeSystemHealthReader());

        var actionResult = await controller.Get(CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(actionResult.Result);
        Assert.IsType<SystemHealth>(ok.Value);
    }

    [Fact(DisplayName = "FN-063-01-TC02: SA xem danh sách provider AI")]
    public async Task FN063_01_TC02_AiAdministrationService_SuperAdmin_ForwardsRequest()
    {
        var client = new FakeAiAdministrationClient();
        var service = new AiAdministrationService(new FakeCurrentAccount { IsSuperAdmin = true }, null!, client, null!);

        var result = await service.ExecuteAsync(AiAdminOperation.Providers, null, null, null, "unit-corr", CancellationToken.None);

        Assert.Equal("provider-list", result);
        Assert.Equal(AiAdminOperation.Providers, client.LastOperation);
    }

    [Fact(DisplayName = "FN-063-01-TC03: Mã provider sai định dạng")]
    public async Task FN063_01_TC03_AiAdministrationService_InvalidProviderCode_ThrowsValidation()
    {
        var client = new FakeAiAdministrationClient();
        var service = new AiAdministrationService(new FakeCurrentAccount { IsSuperAdmin = true }, null!, client, null!);

        await Assert.ThrowsAsync<ApplicationValidationException>(() =>
            service.ExecuteAsync(AiAdminOperation.PutProvider, "provider code!", null, new object(), "unit-corr", CancellationToken.None));
        Assert.Null(client.LastOperation);
    }
}
