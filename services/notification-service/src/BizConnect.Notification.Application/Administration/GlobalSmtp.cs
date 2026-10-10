namespace BizConnect.Notification.Application.Administration;

/// <summary>The single platform email transport. The original catalog ID remains stable for existing configurations.</summary>
public static class GlobalSmtp
{
    public static readonly Guid ProviderId = Guid.Parse("61000000-0000-4000-8000-000000000001");
    public const string ProviderCode = "PLATFORM_SMTP";
    public const string LegacyProviderCode = "SMTP";
}
