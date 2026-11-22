namespace BizConnect.PlatformTenant.Application.Features.AiEntitlements;
public sealed record AiEntitlementSyncResult(int Sent, Guid? NextTenant, int Failed = 0);
