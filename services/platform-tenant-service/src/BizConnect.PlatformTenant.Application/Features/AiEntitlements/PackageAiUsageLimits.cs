
namespace BizConnect.PlatformTenant.Application.Features.AiEntitlements;
/// <summary>Purchased AI limits sent with the entitlement. Unset values are omitted from the JSON, so a package
/// without the newer capacity quotas keeps exactly the snapshot it had before they existed.</summary>
public sealed record PackageAiUsageLimits(long? AnalysesPerMonth)
{
    [System.Text.Json.Serialization.JsonIgnore]
    public bool IsEmpty => AnalysesPerMonth is null;
}
