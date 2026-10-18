using BizConnect.PlatformTenant.Domain.Enums;

namespace BizConnect.PlatformTenant.Application.Tenants;

public sealed record RenewSubscriptionRequest(Guid TargetPlanVersionId);
public sealed record ChangeSubscriptionPlanRequest(Guid TargetPlanVersionId);
public sealed record CancelSubscriptionRequest(string EffectiveMode = "END_OF_TERM");

public static class SubscriptionCancellationReasons
{
    public const string RequestedByAssociation = "Hiệp hội yêu cầu hủy gói nền tảng";
    public const string InitialPurchaseCancelled = "Hiệp hội hủy khoản mua gói nền tảng ban đầu";
}
public sealed record SubscriptionPlanResponse(Guid PlanId, Guid PlanVersionId, int VersionNo,
    decimal PriceAmount, BillingPeriod BillingPeriod);
public sealed record SubscriptionResponse(Guid SubscriptionId, Guid TenantId, SubscriptionPlanResponse PlanVersion,
    TenantSubscriptionStatus Status, DateTimeOffset StartsAt, DateTimeOffset EndsAt,
    Guid? BillingInvoiceId, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt, SubscriptionOperation Operation,
    bool CancelAtPeriodEnd, DateTimeOffset? CancelledAt,
    bool PaymentVerified, bool TenantOperational);
public sealed record QuotaChangeWarning(Guid QuotaId, decimal UsageValue, decimal TargetLimit, string Code);
public sealed record SubscriptionChangeResponse(SubscriptionResponse Subscription, IReadOnlyList<QuotaChangeWarning> Warnings);
