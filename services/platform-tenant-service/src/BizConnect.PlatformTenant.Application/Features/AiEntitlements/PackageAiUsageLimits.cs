
namespace BizConnect.PlatformTenant.Application.Features.AiEntitlements;
/// <summary>Purchased AI limits sent with the entitlement. Unset values are omitted from the JSON, so a package
/// without the newer capacity quotas keeps exactly the snapshot it had before they existed.</summary>
public sealed record PackageAiUsageLimits(long? AnalysesPerMonth, int? MaxConcurrentRequests = null, int? ReservedSlots = null, int? PriorityWeight = null)
{
    [System.Text.Json.Serialization.JsonIgnore]
    public bool IsEmpty => AnalysesPerMonth is null && MaxConcurrentRequests is null && ReservedSlots is null && PriorityWeight is null;
}
