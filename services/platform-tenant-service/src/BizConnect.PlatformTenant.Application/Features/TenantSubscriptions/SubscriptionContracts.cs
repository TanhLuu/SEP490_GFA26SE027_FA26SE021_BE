using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Application.Features.PlatformCatalog;
using System.Text.Json.Serialization;

namespace BizConnect.PlatformTenant.Application.Features.TenantSubscriptions;
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record RenewSubscriptionRequest(Guid ExpectedPlanVersionId, Guid ExpectedSubscriptionId);
public sealed record SubscriptionRenewalPreviewResponse(Guid SubscriptionId, string PlanName, PlanVersionResponse CurrentConfiguration, PlanVersionResponse RenewalConfiguration, DateTimeOffset StartsAt, DateTimeOffset EndsAt, bool PriceChanged, bool BenefitsChanged);
public sealed record ChangeSubscriptionPlanRequest(Guid TargetPlanVersionId, bool AcceptRemainingTimeLoss = false);
public sealed record ActivateSubscriptionNowRequest(bool AcceptRemainingTimeLoss = false);
public static class SubscriptionCancellationReasons
{
    public const string RequestedByAssociation = "Hiệp hội hủy yêu cầu mua gói chưa thanh toán";
    public const string InitialPurchaseCancelled = "Hiệp hội hủy khoản mua gói nền tảng ban đầu";
}

public sealed record SubscriptionPlanResponse(Guid PlanId, Guid PlanVersionId, int VersionNo, decimal PriceAmount, BillingPeriod BillingPeriod);
public sealed record SubscriptionResponse(Guid SubscriptionId, Guid TenantId, SubscriptionPlanResponse PlanVersion, TenantSubscriptionStatus Status, DateTimeOffset StartsAt, DateTimeOffset EndsAt, Guid? BillingInvoiceId, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt, SubscriptionOperation Operation, DateTimeOffset? CancelledAt, bool PaymentVerified, bool TenantOperational, bool ActivatesImmediatelyOnPayment = false);
public sealed record QuotaChangeWarning(Guid QuotaId, decimal UsageValue, decimal TargetLimit, string Code);
public sealed record SubscriptionChangeResponse(SubscriptionResponse Subscription, IReadOnlyList<QuotaChangeWarning> Warnings);
