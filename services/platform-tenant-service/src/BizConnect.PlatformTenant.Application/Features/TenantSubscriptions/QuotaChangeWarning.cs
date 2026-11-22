namespace BizConnect.PlatformTenant.Application.Features.TenantSubscriptions;
public sealed record QuotaChangeWarning(Guid QuotaId, decimal UsageValue, decimal TargetLimit, string Code);
