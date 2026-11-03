namespace BizConnect.PlatformTenant.Application.Features.B2B;
public sealed record ReferralCapability(Guid TenantId, string CapabilityCode, bool IsEnabled, DateTimeOffset EvaluatedAt);
