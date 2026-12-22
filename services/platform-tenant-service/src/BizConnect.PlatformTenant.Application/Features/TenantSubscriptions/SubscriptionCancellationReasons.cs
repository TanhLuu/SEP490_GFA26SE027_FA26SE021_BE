namespace BizConnect.PlatformTenant.Application.Features.TenantSubscriptions;
public static class SubscriptionCancellationReasons
{
    public const string RequestedByAssociation = "Hiệp hội hủy yêu cầu mua gói chưa thanh toán";
    public const string SetupCancelled = "Quản trị nền tảng hủy khởi tạo hiệp hội";
    public const string CancelledByPlatform = "Quản trị nền tảng hủy yêu cầu mua gói chưa thanh toán";
    public const string InitialPurchaseCancelled = "Hiệp hội hủy khoản mua gói nền tảng ban đầu";
}
