using BizConnect.PlatformTenant.Domain.Enums;

namespace BizConnect.PlatformTenant.Application.Tenants;

public sealed record RenewSubscriptionRequest(Guid TargetPlanVersionId);
public sealed record ChangeSubscriptionPlanRequest(Guid TargetPlanVersionId);
public sealed record CancelSubscriptionRequest(string Reason, string EffectiveMode = "END_OF_TERM");
public sealed record SubscriptionPlanResponse(Guid PlanId, Guid PlanVersionId, int VersionNo,
    decimal PriceAmount, string Currency, BillingPeriod BillingPeriod);
public sealed record SubscriptionResponse(Guid SubscriptionId, Guid TenantId, SubscriptionPlanResponse PlanVersion,
    TenantSubscriptionStatus Status, DateTimeOffset StartsAt, DateTimeOffset EndsAt, bool AutoRenew,
    Guid? BillingInvoiceId, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt, SubscriptionOperation Operation,
    bool CancelAtPeriodEnd, string? CancellationReason, DateTimeOffset? CancelledAt,
    bool PaymentVerified, bool TenantOperational);
public sealed record QuotaChangeWarning(Guid QuotaId, decimal UsageValue, decimal TargetLimit, string Code);
public sealed record SubscriptionChangeResponse(SubscriptionResponse Subscription, IReadOnlyList<QuotaChangeWarning> Warnings);
