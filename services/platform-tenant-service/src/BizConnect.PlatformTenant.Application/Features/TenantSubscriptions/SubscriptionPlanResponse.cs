using BizConnect.PlatformTenant.Domain.Enums;

namespace BizConnect.PlatformTenant.Application.Features.TenantSubscriptions;
public sealed record SubscriptionPlanResponse(Guid PlanId, Guid PlanVersionId, int VersionNo, decimal PriceAmount, BillingPeriod BillingPeriod, string? PlanName);
