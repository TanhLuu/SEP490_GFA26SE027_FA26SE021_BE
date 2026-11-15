namespace BizConnect.PlatformTenant.Application.Features.PlatformCatalog;
public sealed record QuotaPolicy(Guid TenantId, string Code, bool Operational, decimal? LimitValue, DateTimeOffset EvaluatedAt, DateTimeOffset ValidUntil, string? TenantStatus = null);
