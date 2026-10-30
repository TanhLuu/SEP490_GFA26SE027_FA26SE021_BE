namespace BizConnect.PlatformTenant.Application.Tenants;

public sealed record ServiceHealth(string Service, bool Reporting, double? UptimeSeconds, double? P95Milliseconds,
    double? ErrorRate, DateTimeOffset? LastReportAt);
/// <summary>Thresholds (Observability:*Threshold*, defaults in <see cref="SystemHealthThresholds"/>) mark a service as over its limit.</summary>
public sealed record SystemHealth(DateTimeOffset CheckedAt, double P95ThresholdMilliseconds, double ErrorRateThreshold,
    IReadOnlyList<ServiceHealth> Services);

public static class SystemHealthThresholds
{
    /// <summary>The API latency target (P95 &lt; 500 ms).</summary>
    public const double DefaultP95Milliseconds = 500;
    public const double DefaultErrorRate = 0.05;
}

public interface ISystemHealthReader
{
    Task<SystemHealth> ReadAsync(CancellationToken ct);
}
