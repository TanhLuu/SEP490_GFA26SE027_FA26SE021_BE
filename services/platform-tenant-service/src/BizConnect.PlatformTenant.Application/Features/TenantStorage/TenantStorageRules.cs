using BizConnect.PlatformTenant.Application.Features.IntegrationEvents;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;

namespace BizConnect.PlatformTenant.Application.Features.TenantStorage;
public static class TenantStorageRules
{
    public static void EnsureCanProvision(Tenant tenant)
    {
        // BillingInvoiceId is bound only by verified payment processing, not invoice creation.
        // A paid initial term may be expired/cancelled after a later renewal or plan change.
        if (tenant.Status is not (TenantStatus.PROVISIONING or TenantStatus.ACTIVE or TenantStatus.SUSPENDED)
            || !tenant.Subscriptions.Any(s => s.Operation == SubscriptionOperation.INITIAL && s.BillingInvoiceId.HasValue))
            throw new ConflictException("Hiệp hội chưa đủ điều kiện khởi tạo dữ liệu; cần xác nhận thanh toán kỳ đầu trước.", "TENANT_PROVISIONING_NOT_ALLOWED");
    }

    public static TenantStorageResponse View(Guid tenantId, IReadOnlyList<TenantStorageServiceStatus> services) => new(tenantId, services.All(s => s.Status == "READY"), services);
}
