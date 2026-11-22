namespace BizConnect.PlatformTenant.Application.Features.TenantOperations;
public sealed record TenantUsageResponse(QuotaSummaryResponse Quota, decimal UsageValue, decimal? EffectiveLimit, decimal? PercentageUsed, DateTimeOffset PeriodStart, DateTimeOffset PeriodEnd, DateTimeOffset CapturedAt);
