using BizConnect.PlatformTenant.Application.Features.PlatformCatalog;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Rules;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Application.Common;

namespace BizConnect.PlatformTenant.Application.Features.TenantSubscriptions;
public static class SubscriptionRules
{
    /// <summary>A suspended association may still renew, so its package does not lapse; the payment never lifts the suspension.</summary>
    public static void EnsureCanPurchase(Tenant tenant, SubscriptionOperation operation)
    {
        if (tenant.Status != TenantStatus.ACTIVE && !(tenant.Status == TenantStatus.SUSPENDED && operation == SubscriptionOperation.RENEW))
            throw new ConflictException(tenant.Status == TenantStatus.SUSPENDED ? "Hiệp hội đang tạm đình chỉ: chỉ gia hạn được gói hiện tại, chưa đổi được gói." : "Hiệp hội phải đang hoạt động để mua hoặc gia hạn gói.");
        if (tenant.Subscriptions.Any(s => s.Status == TenantSubscriptionStatus.PENDING_PAYMENT))
            throw new ConflictException("Đã có kỳ đăng ký chờ xử lý. Thanh toán hoặc hủy yêu cầu chưa trả tiền trước khi mua tiếp.");
    }

    public static TenantSubscription RenewalReference(Tenant tenant, DateTimeOffset now) => CurrentSubscriptionResolver.Resolve(tenant.Subscriptions, now) ?? tenant.Subscriptions.Where(s => (s.CancelledAt ?? s.EndsAt) <= now && s.BillingInvoiceId != null && s.Status != TenantSubscriptionStatus.PENDING_PAYMENT).OrderByDescending(s => s.CancelledAt ?? s.EndsAt).ThenByDescending(s => s.StartsAt).FirstOrDefault() ?? throw new ConflictException("Không có gói đã thanh toán để gia hạn.");
    public static PlanVersionResponse MapRenewalVersion(PlanVersion version) => new(version.PlanVersionId, version.PlanId, version.VersionNo, version.PriceAmount, version.BillingPeriod, version.EffectiveFrom, version.EffectiveTo, version.CreatedAt, version.Features.OrderBy(f => f.Feature.Code).Select(f => new PlanVersionFeatureResponse(f.FeatureId, f.Feature.Code, f.Feature.Name, f.Feature.Status)).ToArray(), version.Quotas.OrderBy(q => q.Quota.Code).Select(q => new PlanVersionQuotaResponse(q.QuotaId, q.Quota.Code, q.Quota.Name, q.Quota.Unit, q.LimitValue)).ToArray());
    public static SubscriptionResponse Map(TenantSubscription s, DateTimeOffset now, bool activatesImmediately = false) => new(s.SubscriptionId, s.TenantId, new(s.PlanVersion.PlanId, s.PlanVersionId, s.PlanVersion.VersionNo, s.PlanVersion.PriceAmount, s.PlanVersion.BillingPeriod), s.Status, s.StartsAt, s.EndsAt, s.BillingInvoiceId, s.CreatedAt, s.UpdatedAt, s.Operation, s.CancelledAt, s.BillingInvoiceId.HasValue, s.Tenant.Status == TenantStatus.ACTIVE && s.IsCurrentAt(now), activatesImmediately);
    public static Tenant RequiredTenant(Tenant? tenant) => tenant ?? throw new NotFoundException("Tenant was not found.");
    public static PlanVersion RequiredRenewalTarget(PlanVersion? version) => version ?? throw new ApplicationValidationException("Gói hiện tại đã ngừng bán hoặc chưa có cấu hình được phép gia hạn. Vui lòng chọn Đổi gói.", "SUBSCRIPTION_RENEWAL_UNAVAILABLE");
}
