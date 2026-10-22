namespace BizConnect.PlatformTenant.Application.Tenants;

public sealed record ServiceHealth(string Service, bool Reporting, double? UptimeSeconds, double? P95Milliseconds,
    double? ErrorRate, DateTimeOffset? LastReportAt);
public sealed record SystemHealth(DateTimeOffset CheckedAt, IReadOnlyList<ServiceHealth> Services);

/// <summary>One sample of a service over time; null where Prometheus had no requests to measure.</summary>
public sealed record HealthPoint(DateTimeOffset At, double? P95Milliseconds, double? ErrorRate);
public sealed record ServiceHealthHistory(string Service, IReadOnlyList<HealthPoint> Points);
/// <summary>Thresholds are drawn on the charts (Observability:*Threshold*, defaults in <see cref="SystemHealthThresholds"/>).</summary>
public sealed record SystemHealthHistory(string Range, DateTimeOffset From, DateTimeOffset To, int StepSeconds,
    double P95ThresholdMilliseconds, double ErrorRateThreshold, IReadOnlyList<ServiceHealthHistory> Services);

/// <summary>The supported windows and their sampling step, bounded so a response stays small (≤ 289 points per service).</summary>
public static class SystemHealthRanges
{
    public static readonly IReadOnlyDictionary<string, (TimeSpan Window, TimeSpan Step)> All =
        new Dictionary<string, (TimeSpan, TimeSpan)>(StringComparer.Ordinal)
        {
            ["1h"] = (TimeSpan.FromHours(1), TimeSpan.FromMinutes(1)),
            ["24h"] = (TimeSpan.FromHours(24), TimeSpan.FromMinutes(5)),
            ["7d"] = (TimeSpan.FromDays(7), TimeSpan.FromHours(1)),
        };
}

public static class SystemHealthThresholds
{
    /// <summary>The API latency target (P95 &lt; 500 ms).</summary>
    public const double DefaultP95Milliseconds = 500;
    public const double DefaultErrorRate = 0.05;
}

public interface ISystemHealthReader
{
    Task<SystemHealth> ReadAsync(CancellationToken ct);
    Task<SystemHealthHistory> HistoryAsync(string range, CancellationToken ct);
}
