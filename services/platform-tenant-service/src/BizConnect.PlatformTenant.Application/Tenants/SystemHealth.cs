namespace BizConnect.PlatformTenant.Application.Tenants;

public sealed record ServiceHealth(string Service, bool Reporting, double? UptimeSeconds, double? P95Milliseconds,
    double? ErrorRate, DateTimeOffset? LastReportAt);
public sealed record SystemHealth(DateTimeOffset CheckedAt, IReadOnlyList<ServiceHealth> Services);
public interface ISystemHealthReader
{
    Task<SystemHealth> ReadAsync(CancellationToken ct);
}
