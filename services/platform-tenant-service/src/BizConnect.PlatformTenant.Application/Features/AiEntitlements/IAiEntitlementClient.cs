namespace BizConnect.PlatformTenant.Application.Features.AiEntitlements;
public interface IAiEntitlementClient
{
    Task SendAsync(AiEntitlementSnapshot snapshot, CancellationToken ct);
}
