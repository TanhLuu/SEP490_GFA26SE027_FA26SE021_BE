namespace BizConnect.PlatformTenant.Application.Features.AiEntitlements;
public static class AiEntitlementRules
{
    public const string FeatureCode = "AI_ACCESS";
    public static IReadOnlyList<string> FeatureCodes { get; } = Array.AsReadOnly(new[] { FeatureCode, "B2B_NETWORKING", "ADVANCED_ANALYTICS" });
}
