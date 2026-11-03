namespace BizConnect.PlatformTenant.Infrastructure.External;
public sealed class IamTransportOptions
{
    public const string SectionName = "PlatformIntegration";
    public string Address { get; init; } = string.Empty;
    public int TimeoutSeconds { get; init; } = 10;
}
